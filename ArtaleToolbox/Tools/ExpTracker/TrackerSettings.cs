using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.ExpTracker;

/// <summary>經驗效率浮窗的設定，存在 %AppData%\ArtaleToolbox\exp-tracker.json。</summary>
public sealed class TrackerSettings : IFloatingSettings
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

    public static readonly int[] Intervals = { 1, 2, 3, 5, 10, 15, 30, 60 };

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "exp-tracker.json");

    // 讀不到上次的設定就用預設值；記不住設定不影響使用，不跳訊息
    public static TrackerSettings Load() => JsonFile.Load<TrackerSettings>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
