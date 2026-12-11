using System.Text.Json;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>經驗效率浮窗的設定，存在 %AppData%\GameToolbox\exp-tracker.json。</summary>
public sealed class TrackerSettings
{
    public Keys StartKey { get; set; } = Keys.F7;
    public Keys ResetKey { get; set; } = Keys.F8;
    public int IntervalSeconds { get; set; } = 15;

    // 擷取來源（遊戲視窗）
    public string? SourceTitle { get; set; }
    public string? SourceProcess { get; set; }

    public string Theme { get; set; } = "normal";
    public double Opacity { get; set; } = 1.0;
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    /// <summary>在浮窗下方一起顯示生怪倒數（按鍵、秒數沿用生怪倒數工具的設定）。</summary>
    public bool ShowRespawn { get; set; }

    public static readonly int[] Intervals = { 5, 10, 15, 30, 60 };

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameToolbox", "exp-tracker.json");

    public static TrackerSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<TrackerSettings>(File.ReadAllText(FilePath)) ?? new TrackerSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 讀不到上次的設定就用預設值
        }
        return new TrackerSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 記不住設定不影響使用
        }
    }
}
