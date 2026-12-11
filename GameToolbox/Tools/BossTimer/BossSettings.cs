using System.Text.Json;

namespace GameToolbox.Tools.BossTimer;

/// <summary>一個倒數器（BOSS 的一個技能）的內容：名稱、冷卻秒數、是否啟用、是否自動循環。按鍵不在這裡，見 <see cref="BossSettings.Keys"/>。</summary>
public sealed class BossSlot
{
    public string Name { get; set; } = "";
    public int Seconds { get; set; } = 600;
    public bool Enabled { get; set; }

    /// <summary>自動循環：時間到後自動從頭再倒數，不用再按重置鍵（固定間隔施放的技能）。</summary>
    public bool Loop { get; set; }

    public BossSlot Clone() => (BossSlot)MemberwiseClone();
}

/// <summary>一組有名稱的倒數器設定（例如一隻 BOSS）：五個倒數器的啟用狀態、名稱、秒數、自動循環，以及剩幾秒轉紅。</summary>
public sealed class BossPreset
{
    public string Name { get; set; } = "";
    public List<BossSlot> Slots { get; set; } = new();
    public int WarnSeconds { get; set; } = 30;

    public BossPreset Clone() => new() { Name = Name, Slots = Slots.Select(s => s.Clone()).ToList(), WarnSeconds = WarnSeconds };

    /// <summary>選單上顯示的摘要，例如「預設（2 個）」。</summary>
    public string Summary => $"{Name}（{Slots.Count(s => s.Enabled)} 個）";

    public override string ToString() => Name;
}

/// <summary>BOSS 技能冷卻計時器的設定，存在 %AppData%\GameToolbox\boss-timer.json。</summary>
public sealed class BossSettings
{
    public const int MaxSlots = 5;
    public const string DefaultPresetName = "預設";

    /// <summary>目前使用中的五個倒數器（套用方案時從方案複製過來）。</summary>
    public List<BossSlot> Slots { get; set; } = new();
    public int WarnSeconds { get; set; } = 30;

    /// <summary>每個倒數器的重置鍵（含修飾鍵）。按鍵不隨方案切換，換方案時按鍵位置不變。</summary>
    public List<Keys> Keys { get; set; } = new();

    public List<BossPreset> Presets { get; set; } = new();
    public string? ActivePreset { get; set; }

    public string Theme { get; set; } = "normal";
    public double Opacity { get; set; } = 0.9;
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    public static Keys DefaultKey(int index) => System.Windows.Forms.Keys.Control | (System.Windows.Forms.Keys.D1 + index);

    public static BossSlot DefaultSlot(int index) => new() { Name = $"技能 {index + 1}", Seconds = 600, Enabled = index == 0 };

    /// <summary>套用方案：把方案的倒數器複製成目前使用中的值並存檔。</summary>
    public void ApplyPreset(BossPreset preset)
    {
        Slots = preset.Slots.Select(s => s.Clone()).ToList();
        WarnSeconds = preset.WarnSeconds;
        ActivePreset = preset.Name;
        Normalize();
        Save();
    }

    /// <summary>補齊五個倒數器與按鍵、修正手改過的值，沒有方案時用目前的設定建一個。</summary>
    private void Normalize()
    {
        Slots ??= new();
        Keys ??= new();
        Presets ??= new();
        FixSlots(Slots);
        while (Keys.Count < MaxSlots) Keys.Add(DefaultKey(Keys.Count));
        if (Keys.Count > MaxSlots) Keys.RemoveRange(MaxSlots, Keys.Count - MaxSlots);
        WarnSeconds = Math.Max(0, WarnSeconds);

        Presets.RemoveAll(p => string.IsNullOrWhiteSpace(p?.Name));
        foreach (var p in Presets)
        {
            p.Slots ??= new();
            FixSlots(p.Slots);
        }
        if (Presets.Count == 0)
        {
            Presets.Add(new BossPreset { Name = DefaultPresetName, Slots = Slots.Select(s => s.Clone()).ToList(), WarnSeconds = WarnSeconds });
            ActivePreset = DefaultPresetName;
        }
        if (ActivePreset is null || Presets.All(p => p.Name != ActivePreset))
            ActivePreset = Presets[0].Name;
    }

    private static void FixSlots(List<BossSlot> slots)
    {
        slots.RemoveAll(s => s is null);
        while (slots.Count < MaxSlots) slots.Add(DefaultSlot(slots.Count));
        if (slots.Count > MaxSlots) slots.RemoveRange(MaxSlots, slots.Count - MaxSlots);
        for (int i = 0; i < slots.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(slots[i].Name)) slots[i].Name = $"技能 {i + 1}";
            slots[i].Seconds = Math.Clamp(slots[i].Seconds, 1, MaxSeconds);
        }
    }

    public const int MaxSeconds = 24 * 3600 - 1;

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameToolbox", "boss-timer.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static BossSettings Load()
    {
        BossSettings settings = new();
        try
        {
            if (File.Exists(FilePath))
                settings = JsonSerializer.Deserialize<BossSettings>(File.ReadAllText(FilePath)) ?? new BossSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            MessageBox.Show($"讀取設定失敗，將使用預設值。\n{ex.Message}", "BOSS 技能計時");
            settings = new BossSettings();
        }
        settings.Normalize();
        return settings;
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
            MessageBox.Show($"儲存設定失敗：\n{ex.Message}", "BOSS 技能計時");
        }
    }
}
