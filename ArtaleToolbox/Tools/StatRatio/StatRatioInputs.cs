using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.StatRatio;

/// <summary>屬攻比計算機的輸入值，關閉時存到 %AppData%\ArtaleToolbox\stat-ratio.json。</summary>
public sealed class StatRatioInputs
{
    public string Weapon { get; set; } = "弓";

    // 能力值視窗上一定準的數字：表攻、主屬性、副屬性（攻擊力與熟練度由這些反推）
    public int MinDamage { get; set; } = 2290;
    public int MaxDamage { get; set; } = 3802;
    public int Main { get; set; } = 700;
    public int Secondary { get; set; } = 105;

    /// <summary>畫面上顯示的「攻擊」，選填（0 = 不填），只用來和反推的實際攻擊力比較。</summary>
    public int DisplayedAttack { get; set; }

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
