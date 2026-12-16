namespace ArtaleToolbox.Tools.StatRatio;

/// <summary>
/// 一種武器：最大傷害用 <see cref="MaxCoef"/>、最小傷害用 <see cref="MinCoef"/>（揮砍與突刺係數不同的武器，兩者不同）。
/// 係數取自 Artale 社群工具（artale-tools）。
/// </summary>
public sealed record Weapon(string Name, double MaxCoef, double MinCoef, string MainStat, string SecondaryStat)
{
    public override string ToString() => MaxCoef == MinCoef ? $"{Name}（{MaxCoef}）" : $"{Name}（{MaxCoef} / {MinCoef}）";

    public static readonly IReadOnlyList<Weapon> All = new Weapon[]
    {
        new("單手劍", 4.2, 4.2, "力量", "敏捷"),
        new("雙手劍", 4.8, 4.8, "力量", "敏捷"),
        new("單手斧／單手棍", 4.8, 3.6, "力量", "敏捷"),
        new("雙手斧／雙手棍", 5.2, 4.0, "力量", "敏捷"),
        new("槍", 5.2, 3.5, "力量", "敏捷"),
        new("矛", 5.1, 3.6, "力量", "敏捷"),
        new("指虎", 4.8, 4.8, "力量", "敏捷"),
        new("弓", 3.4, 3.4, "敏捷", "力量"),
        new("弩", 3.6, 3.6, "敏捷", "力量"),
        new("火槍", 3.6, 3.6, "敏捷", "力量"),
        new("拳套", 3.6, 3.6, "幸運", "力量＋敏捷"),
        new("短劍", 4.2, 3.6, "幸運", "力量＋敏捷"),
    };
}

/// <summary>
/// 角色目前的傷害組成：<see cref="KMax"/>、<see cref="KMin"/> 是公式括號裡的屬性部分，
/// 表攻最大 = KMax × 攻擊力 ÷ 100，表攻最小 = KMin × 攻擊力 ÷ 100。
/// </summary>
public readonly record struct Build(Weapon Weapon, double KMax, double KMin, double Attack, double Mastery)
{
    /// <summary>主屬性每點對最小傷害的貢獻（係數 × 0.9 × 熟練度）。</summary>
    public double MinCoefEff => Weapon.MinCoef * 0.9 * Mastery;

    /// <summary>用主屬性、副屬性建立。</summary>
    public static Build FromStats(Weapon w, double main, double secondary, double attack, double mastery) =>
        new(w, main * w.MaxCoef + secondary, main * w.MinCoef * 0.9 * mastery + secondary, attack, mastery);

    /// <summary>用能力值視窗的表攻建立（不需要知道主、副屬性各多少）。</summary>
    public static Build FromRange(Weapon w, double min, double max, double attack, double mastery) =>
        new(w, max * 100 / attack, min * 100 / attack, attack, mastery);

    public double Max => KMax * Attack / 100;
    public double Min => KMin * Attack / 100;
    public double Average => (Max + Min) / 2;

    /// <summary>屬攻比（看最大傷害）：加 1 攻擊力的最大傷害增加量，等於加幾點主屬性。</summary>
    public double RatioByMax => KMax / (Weapon.MaxCoef * Attack);

    /// <summary>屬攻比（看平均傷害，含熟練度）。</summary>
    public double RatioByAverage => (KMax + KMin) / ((Weapon.MaxCoef + MinCoefEff) * Attack);

    /// <summary>加上裝備、加點等變化後的新組成。</summary>
    public Build Plus(double attack, double main, double secondary) => this with
    {
        KMax = KMax + Weapon.MaxCoef * main + secondary,
        KMin = KMin + MinCoefEff * main + secondary,
        Attack = Attack + attack,
    };
}
