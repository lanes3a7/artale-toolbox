using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.BossTimer;

/// <summary>一個倒數器（BOSS 的一個技能）的內容：名稱、冷卻秒數、是否啟用、是否自動循環。按鍵不在這裡，見 <see cref="BossSettings.Keys"/>。</summary>
public sealed class BossSlot
{
    public string Name { get; set; } = "";
    public int Seconds { get; set; } = 600;
    public bool Enabled { get; set; }

    /// <summary>自動循環：時間到後自動從頭再倒數，不用再按重置鍵（固定間隔施放的技能）。</summary>
    public bool Loop { get; set; }

    /// <summary>語音提醒：轉紅時唸出「X秒後名稱」（括號裡的不唸，見 <see cref="SpokenName"/>）。預設關閉，每個倒數器各自勾選。</summary>
    public bool Voice { get; set; }

    public BossSlot Clone() => (BossSlot)MemberwiseClone();

    /// <summary>語音唸的名稱：括號（半形 () 或全形 （））裡的內容不唸，例如「黑鎖(F1)」只唸「黑鎖」。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string SpokenName => Spoken(Name);

    internal static string Spoken(string name)
    {
        string s = name;
        // 由內往外拿掉成對的括號（可以有巢狀），沒關上的括號從那裡到結尾都不唸
        for (string prev = ""; prev != s;)
        {
            prev = s;
            s = Paren.Replace(s, "");
        }
        int open = s.IndexOfAny(new[] { '(', '（' });
        if (open >= 0) s = s[..open];
        return s.Replace(")", "").Replace("）", "").Trim();
    }

    private static readonly System.Text.RegularExpressions.Regex Paren = new(@"[(（][^()（）]*[)）]");
}

/// <summary>一組有名稱的倒數器設定（例如一隻 BOSS）：1～10 個倒數器的啟用狀態、名稱、秒數、自動循環、語音，以及剩幾秒轉紅。</summary>
public sealed class BossPreset : IPreset<BossPreset>
{
    public string Name { get; set; } = "";
    public List<BossSlot> Slots { get; set; } = new();
    public int WarnSeconds { get; set; } = 30;

    public BossPreset Clone() => new() { Name = Name, Slots = Slots.Select(s => s.Clone()).ToList(), WarnSeconds = WarnSeconds };

    /// <summary>選單上顯示的摘要，例如「預設（2 個）」。</summary>
    public string Summary => $"{Name}（{Slots.Count(s => s.Enabled)} 個）";

    public override string ToString() => Name;
}

/// <summary>BOSS 技能冷卻計時器的設定，存在 %AppData%\ArtaleToolbox\boss-timer.json。</summary>
public sealed class BossSettings : IFloatingSettings
{
    public const int MaxSlots = 10;
    public const string DefaultPresetName = "預設";

    /// <summary>目前使用中的倒數器（1～10 個，套用方案時從方案複製過來）。</summary>
    public List<BossSlot> Slots { get; set; } = new();
    public int WarnSeconds { get; set; } = 30;

    /// <summary>第 1～10 個倒數器的重置鍵（含修飾鍵），固定 10 個。按鍵不隨方案切換，換方案時按鍵位置不變。</summary>
    public List<Keys> Keys { get; set; } = new();

    public List<BossPreset> Presets { get; set; } = new();
    public string? ActivePreset { get; set; }

    public string Theme { get; set; } = "normal";
    public double Opacity { get; set; } = 0.9;
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    /// <summary>預設 Ctrl+1～Ctrl+9，第 10 個是 Ctrl+0。</summary>
    public static Keys DefaultKey(int index) => System.Windows.Forms.Keys.Control | (System.Windows.Forms.Keys.D0 + (index + 1) % 10);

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

    /// <summary>整理倒數器數量、補齊 10 個按鍵、修正手改過的值，沒有方案時用目前的設定建一個。</summary>
    internal void Normalize()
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
        if (slots.Count > MaxSlots) slots.RemoveRange(MaxSlots, slots.Count - MaxSlots);
        // 舊版固定 5／8 個，會補上沒用到的預設倒數器：結尾沒啟用、內容也沒改過的拿掉，設定畫面只列真的有用的
        while (slots.Count > 1 && IsUntouchedDefault(slots[^1], slots.Count - 1))
            slots.RemoveAt(slots.Count - 1);
        if (slots.Count == 0) slots.Add(DefaultSlot(0));
        for (int i = 0; i < slots.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(slots[i].Name)) slots[i].Name = $"技能 {i + 1}";
            slots[i].Seconds = Math.Clamp(slots[i].Seconds, 1, MaxSeconds);
        }
    }

    private static bool IsUntouchedDefault(BossSlot s, int index) =>
        !s.Enabled && !s.Loop && !s.Voice && s.Seconds == 600 && s.Name == DefaultSlot(index).Name;

    public const int MaxSeconds = 24 * 3600 - 1;

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "boss-timer.json");

    public static BossSettings Load()
    {
        var settings = JsonFile.Load<BossSettings>(FilePath, "BOSS 技能計時");
        settings.Normalize();
        return settings;
    }

    public void Save() => JsonFile.Save(FilePath, this, "BOSS 技能計時");
}
