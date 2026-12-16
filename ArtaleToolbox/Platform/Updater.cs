using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ArtaleToolbox.Common;

namespace ArtaleToolbox.Platform;

/// <summary>GitHub Releases 上的一個新版本。</summary>
public sealed record UpdateInfo(Version Version, string Tag, string Notes, string DownloadUrl, long Size, string? Sha256, string PageUrl);

/// <summary>
/// 自動更新：啟動時查 GitHub Releases 的最新版，比目前版本新就問使用者要不要升級；
/// 升級時把新 exe 下載到同一個資料夾，驗證大小與 SHA-256 後，程式結束、由一段 PowerShell 換檔並重新開啟。
/// 來源 repo 寫在專案檔的 UpdateRepo（例如 owner/name）；空的就不檢查。發版時把 release/ArtaleToolbox.exe 上傳成 Release 的附件。
/// </summary>
public static class Updater
{
    public const string AssetName = "ArtaleToolbox.exe";

    /// <summary>GitHub repo（owner/name），取自專案檔的 UpdateRepo；沒設定時為 null。</summary>
    public static string? Repo { get; } = typeof(Updater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "UpdateRepo")?.Value is { Length: > 0 } r ? r : null;

    public static Version Current { get; } = Normalize(typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0));

    private static readonly string SettingsPath = JsonFile.AppDataPath("ArtaleToolbox", "update.json");

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; // 下載大檔，逾時改由呼叫端的 CancellationToken 控制
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ArtaleToolbox-Updater", Current.ToString()));
        return http;
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(v.Minor, 0));

    // ───────────── 檢查 ─────────────

    /// <summary>查最新版；比目前版本新、而且不是使用者選擇略過的版本才回傳。網路或格式有問題一律回傳 null（不打擾使用者）。</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken cancel)
    {
        // GAMETOOLBOX_UPDATE_URL：測試用，改查指定網址（格式同 GitHub 的 releases/latest）
        string? url = Environment.GetEnvironmentVariable("GAMETOOLBOX_UPDATE_URL") is { Length: > 0 } test ? test
            : Repo is null ? null : $"https://api.github.com/repos/{Repo}/releases/latest";
        if (url is null)
            return null;
        CleanUpLeftovers();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await Http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
                return null;
            var info = Parse(await response.Content.ReadAsStringAsync(timeout.Token), Current);
            if (info is null || info.Tag == LoadSettings().SkippedTag)
                return null;
            return info;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>解析 GitHub「最新 Release」的回應；版本不比 <paramref name="current"/> 新或沒有 exe 附件時回傳 null。</summary>
    internal static UpdateInfo? Parse(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("draft", out var draft) && draft.GetBoolean() ||
            root.TryGetProperty("prerelease", out var pre) && pre.GetBoolean())
            return null;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version) || Normalize(version) <= Normalize(current))
            return null;

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(asset.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase))
                continue;
            string? sha = asset.TryGetProperty("digest", out var d) && d.GetString() is { } digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                ? digest["sha256:".Length..].ToLowerInvariant()
                : null;
            return new UpdateInfo(
                Normalize(version), tag,
                (root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "").Replace("**", "").Trim(),
                asset.GetProperty("browser_download_url").GetString() ?? "",
                asset.GetProperty("size").GetInt64(),
                sha,
                root.TryGetProperty("html_url", out var page) ? page.GetString() ?? "" : "");
        }
        return null;
    }

    // ───────────── 略過版本 ─────────────

    public sealed class Settings
    {
        public string? SkippedTag { get; set; }

        /// <summary>上次開啟時的版本，用來判斷是不是剛升級完。</summary>
        public string? LastRunVersion { get; set; }
    }

    private static Settings LoadSettings() => JsonFile.Load<Settings>(SettingsPath);

    public static void Skip(UpdateInfo info)
    {
        var settings = LoadSettings();
        settings.SkippedTag = info.Tag;
        JsonFile.Save(SettingsPath, settings);
    }

    /// <summary>記下這次開啟的版本；如果比上次開啟的版本新（剛升級完）回傳 true。第一次使用（沒有紀錄）不算。</summary>
    public static bool RecordRunAndCheckUpgraded()
    {
        var settings = LoadSettings();
        string current = Current.ToString();
        if (settings.LastRunVersion == current)
            return false;
        bool upgraded = Version.TryParse(settings.LastRunVersion, out var last) && last < Current;
        settings.LastRunVersion = current;
        JsonFile.Save(SettingsPath, settings);
        return upgraded;
    }

    // ───────────── 下載與換檔 ─────────────

    private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;
    private static string DownloadPath => ExePath + ".download";
    private static string ReadyPath => ExePath + ".update";

    /// <summary>程式所在的資料夾能不能寫入（放在 Program Files 之類的地方就不能自動換檔）。</summary>
    public static bool CanReplaceSelf()
    {
        try
        {
            string probe = ExePath + ".write-test";
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void CleanUpLeftovers()
    {
        foreach (var path in new[] { DownloadPath, ReadyPath })
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>下載新版並驗證；<paramref name="progress"/> 回報 0～1。失敗時丟出例外（訊息可直接給使用者看）。</summary>
    public static async Task DownloadAsync(UpdateInfo info, IProgress<double> progress, CancellationToken cancel)
    {
        File.Delete(DownloadPath);
        using (var response = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(cancel);
            await using var target = new FileStream(DownloadPath, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[1 << 16];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancel)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancel);
                sha.AppendData(buffer, 0, read);
                done += read;
                progress.Report(info.Size > 0 ? Math.Min(1.0, (double)done / info.Size) : 0);
            }
            if (done != info.Size)
                throw new InvalidDataException($"下載不完整（{done:N0} / {info.Size:N0} bytes）。");
            if (info.Sha256 is not null && Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant() != info.Sha256)
                throw new InvalidDataException("下載的檔案驗證碼不符，可能已損壞。");
        }

        // 確認是這個程式的新版，而不是別的檔案
        var ver = FileVersionInfo.GetVersionInfo(DownloadPath);
        if (ver.ProductName != AppShell.AppName || new Version(ver.FileMajorPart, ver.FileMinorPart) != info.Version)
            throw new InvalidDataException("下載的檔案不是預期的版本。");
        File.Move(DownloadPath, ReadyPath, overwrite: true);
    }

    /// <summary>
    /// 結束程式，並由背景的 PowerShell 等程式關閉後把新版換上、重新開啟。
    /// 換檔失敗（例如被防毒鎖住）會保留舊版並照常開啟舊版。
    /// </summary>
    public static void ApplyAndRestart()
    {
        static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
        string script = $$"""
            $ErrorActionPreference = 'Stop'
            try { Wait-Process -Id {{Environment.ProcessId}} -Timeout 60 } catch { }
            $exe = {{Quote(ExePath)}}
            $new = {{Quote(ReadyPath)}}
            for ($i = 0; $i -lt 30; $i++) {
              try { Move-Item -LiteralPath $new -Destination $exe -Force; break } catch { Start-Sleep -Milliseconds 500 }
            }
            Start-Process -FilePath $exe -WorkingDirectory (Split-Path -LiteralPath $exe)
            """;
        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand " +
                        Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        AppShell.Exit();
    }

    public static void OpenPage(UpdateInfo info)
    {
        try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
}
