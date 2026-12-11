using System.Text.Json;

using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>使用者設定，存於 %AppData%\RespawnTimer\settings.json。</summary>
public sealed class Settings
{
    /// <summary>按一下就重置的鍵（含 Ctrl / Shift / Alt 修飾鍵）。</summary>
    public Keys ResetKey { get; set; } = Keys.F1;
    public bool SingleResetEnabled { get; set; } = true;

    /// <summary>累積按 <see cref="DoubleResetCount"/> 下才重置的鍵（含修飾鍵），每下之間不限時間。</summary>
    public Keys DoubleResetKey { get; set; } = Keys.F2;
    public bool DoubleResetEnabled { get; set; } = false;

    public const int MinPressCount = 2;
    public const int MaxPressCount = 10;

    /// <summary>連按重置需要累積幾下（2～10）。</summary>
    public int DoubleResetCount { get; set; } = 2;

    /// <summary>讀到舊設定檔或手改過的值時，夾回有效範圍。</summary>
    public int PressCount => Math.Clamp(DoubleResetCount, MinPressCount, MaxPressCount);

    /// <summary>第一次重生秒數。</summary>
    public double FirstRespawnSeconds { get; set; } = 25;

    /// <summary>未重置時的第二次重生秒數（從重置起算）。</summary>
    public double SecondRespawnSeconds { get; set; } = 63;
    public bool SecondEnabled { get; set; } = true;

    /// <summary>未重置時的第三次重生秒數（從重置起算）。</summary>
    public double ThirdRespawnSeconds { get; set; } = 101;
    public bool ThirdEnabled { get; set; } = false;

    /// <summary>剩餘幾秒時轉為紅字。</summary>
    public double WarnSeconds { get; set; } = 5;

    /// <summary>
    /// 存下來的秒數方案（不同地圖、不同王的重生時間）。上面的秒數是目前使用中的值，套用方案時從方案複製過來。
    /// </summary>
    public List<RespawnPreset> Presets { get; set; } = new();

    /// <summary>目前套用的方案名稱。</summary>
    public string? ActivePreset { get; set; }

    /// <summary>舊版設定沒有方案時，把目前的秒數存成這個名稱的方案。</summary>
    public const string DefaultPresetName = "魚屋";

    /// <summary>套用方案：把方案的秒數複製成目前使用中的值並存檔。</summary>
    public void ApplyPreset(RespawnPreset preset)
    {
        preset.ApplyTo(this);
        ActivePreset = preset.Name;
        Save();
    }

    private void EnsurePresets()
    {
        Presets ??= new();
        Presets.RemoveAll(p => string.IsNullOrWhiteSpace(p.Name));
        if (Presets.Count == 0)
        {
            Presets.Add(RespawnPreset.From(DefaultPresetName, this));
            ActivePreset = DefaultPresetName;
        }
        if (ActivePreset is null || Presets.All(p => p.Name != ActivePreset))
            ActivePreset = Presets[0].Name;
    }

    /// <summary>外觀主題 Id（見 Theme.All）。</summary>
    public string Theme { get; set; } = "normal";

    public int? WindowX { get; set; }
    public int? WindowY { get; set; }
    public double Opacity { get; set; } = 0.9;

    /// <summary>依序列出啟用中的重生時間點（秒，從重置起算）。</summary>
    public IReadOnlyList<double> EnabledRespawnTimes()
    {
        var times = new List<double> { FirstRespawnSeconds };
        if (SecondEnabled) times.Add(SecondRespawnSeconds);
        if (ThirdEnabled) times.Add(ThirdRespawnSeconds);
        return times;
    }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RespawnTimer", "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                loaded.EnsurePresets();
                return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show($"讀取設定失敗，將使用預設值。\n{ex.Message}", "重生計時器");
        }
        var fresh = new Settings();
        fresh.EnsurePresets();
        return fresh;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"儲存設定失敗：\n{ex.Message}", "重生計時器");
        }
    }
}
