using System.Text.Encodings.Web;
using System.Text.Json;

namespace ArtaleToolbox.Common;

/// <summary>
/// 設定檔的讀寫（%AppData% 底下的 JSON）。各工具的 Settings 都透過這裡存取，錯誤處理一致。
/// <para>
/// 讀取失敗（檔案壞掉、沒權限）時回傳預設值；有給 <c>errorTitle</c> 時跳訊息告訴使用者，否則默默用預設值（記不住設定不影響使用的工具）。
/// </para>
/// </summary>
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 中文直接存成中文，檔案可讀也比較小
    };

    /// <summary>%AppData% 底下的路徑，例如 <c>AppDataPath("ArtaleToolbox", "boss-timer.json")</c>。</summary>
    public static string AppDataPath(params string[] parts) =>
        Path.Combine(new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) }.Concat(parts).ToArray());

    public static T Load<T>(string path, string? errorTitle = null) where T : new()
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or NotSupportedException)
        {
            if (errorTitle is not null)
                MessageBox.Show($"讀取設定失敗，將使用預設值。\n{ex.Message}", errorTitle);
        }
        return new T();
    }

    public static void Save<T>(string path, T value, string? errorTitle = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(value, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (errorTitle is not null)
                MessageBox.Show($"儲存設定失敗：\n{ex.Message}", errorTitle);
        }
    }
}
