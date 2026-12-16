using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.StatRatio;

/// <summary>屬攻比計算機的輸入值，關閉時存到 %AppData%\ArtaleToolbox\stat-ratio.json。</summary>
public sealed class StatRatioInputs
{
    public string Weapon { get; set; } = "弓";

    /// <summary>true：用表攻算；false：用主、副屬性算。</summary>
    public bool UseRange { get; set; } = true;

    public int MinDamage { get; set; } = 360;
    public int MaxDamage { get; set; } = 642;
    public int Main { get; set; } = 300;
    public int Secondary { get; set; } = 50;
    public int Attack { get; set; } = 60;
    public int Mastery { get; set; } = 60;

    public Change OptionA { get; set; } = new() { Attack = 2 };
    public Change OptionB { get; set; } = new() { Main = 10 };

    public sealed class Change
    {
        public int Attack { get; set; }
        public int Main { get; set; }
        public int Secondary { get; set; }
    }

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "stat-ratio.json");

    public static StatRatioInputs Load() => JsonFile.Load<StatRatioInputs>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
