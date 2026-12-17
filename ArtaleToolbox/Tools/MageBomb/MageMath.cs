namespace ArtaleToolbox.Tools.MageBomb;

/// <summary>大招：暴風雪（冰雷大魔導士）、火流星（火毒大魔導士）、天怒（主教）。</summary>
public enum MageSkill { Blizzard, Meteor, Genesis }

/// <summary>算傷害用的角色數值與加成。</summary>
/// <param name="Mastery">熟練度（0–1），Artale 大招是 80%。</param>
/// <param name="SkillAttack">技能攻擊力，例如暴風雪 30 等是 570。</param>
/// <param name="Crash">魔防消除的傷害倍率（1.1 = 110%）。</param>
/// <param name="Amplify">魔力激發的傷害倍率（1.5 = 150%），在扣完魔防之後才乘。</param>
public sealed record MageStats(int Matk, int Int, double Mastery, int SkillAttack, double Crash, double Amplify);

/// <summary>
/// 法師大招的傷害與打死機率，算法照「Artale 大法 1 刀魔攻需求表」（philip.c.，Pilao 修改）：
/// <code>
/// 最大 = ((魔攻² + 魔攻×1000) / 300 + 0.5×智力) × 技能攻擊力/100 × 魔防消除 × 屬性 − 魔防×0.5×(1 + 1%×等差)，再 × 魔力激發
/// 最小 = 同上，但「魔攻×1000」改成「魔攻×1000×0.9×熟練度」
/// </code>
/// 和舊版楓之谷的法師公式相同（(魔攻²/1000 + 魔攻)/30 + 智力/200）。每一下的傷害在最小到最大之間平均分布，
/// 幾下打死的機率用卷積精確計算（同表上的 KILL_PROB_CONV）。
/// 原表為了反推魔攻把智力固定成「魔攻 − 130」、熟練度 80%、等差 0、屬性看怪物名稱；這裡都改成可以自己填或從怪物資料帶入。
/// </summary>
public static class MageMath
{
    public const int MaxSkillLevel = 30;

    public static string Name(MageSkill s) => s switch
    {
        MageSkill.Blizzard => "暴風雪",
        MageSkill.Meteor => "火流星",
        _ => "天怒",
    };

    /// <summary>技能的屬性在怪物資料屬性陣列中的位置（冰、雷、火、毒、聖）。</summary>
    public static int ElementIndex(MageSkill s) => s switch
    {
        MageSkill.Blizzard => 0,
        MageSkill.Meteor => 2,
        _ => 4,
    };

    /// <summary>技能攻擊力：1–20 等每級 +10，21–30 等天怒每級 +13、其他每級 +5（同原表的技能表）。</summary>
    public static int SkillAttack(MageSkill s, int level)
    {
        level = Math.Clamp(level, 1, MaxSkillLevel);
        int at20 = s == MageSkill.Genesis ? 540 : 520;
        return level <= 20 ? at20 - (20 - level) * 10 : at20 + (level - 20) * (s == MageSkill.Genesis ? 13 : 5);
    }

    /// <summary>每次施放的 MP（不含魔力激發加倍）。</summary>
    public static int SkillMp(MageSkill s, int level)
    {
        level = Math.Clamp(level, 1, MaxSkillLevel);
        int at20 = s == MageSkill.Genesis ? 7000 : 4000;
        int step = s == MageSkill.Genesis ? 200 : 100;
        return level <= 20 ? at20 - (20 - level) * step : at20 - (level - 20) * 50;
    }

    /// <summary>施放間隔（毫秒）：原表主教 2700、大魔導士 3060。</summary>
    public static int CastMs(MageSkill s) => s == MageSkill.Genesis ? 2700 : 3060;

    /// <summary>屬性倍率：免疫 0、抗性 0.5、弱點 1.5，其他 1。</summary>
    public static double ElementRate(MageSkill s, bool[] weak, bool[] strong, bool[] immune)
    {
        int i = ElementIndex(s);
        bool Has(bool[] f) => i < f.Length && f[i];
        return Has(immune) ? 0 : Has(strong) ? 0.5 : Has(weak) ? 1.5 : 1;
    }

    /// <summary>
    /// 原表的屬性標記換成倍率（照原表公式）：標記是怪物本身的屬性。
    /// 暴風雪：冰 ×0.5；火、強火、弱…冰 ×1.5。火流星：強火 ×1；火 ×0.5；冰、弱…火 ×1.5。
    /// 天怒原表沒有算，這裡把「死」（不死系）當成弱聖 ×1.5。
    /// </summary>
    public static double SheetElementRate(MageSkill s, string tag)
    {
        bool weakTo(string e) => tag.StartsWith('弱') && tag.Contains(e);
        return s switch
        {
            MageSkill.Blizzard => tag.StartsWith('冰') ? 0.5 : tag.StartsWith("強火") || tag.StartsWith('火') || weakTo("冰") ? 1.5 : 1,
            MageSkill.Meteor => tag.StartsWith("強火") ? 1 : tag.StartsWith('火') ? 0.5 : tag.StartsWith('冰') || weakTo("火") ? 1.5 : 1,
            _ => tag.StartsWith('死') ? 1.5 : 1,
        };
    }

    /// <summary>魔防造成的減傷：魔防 × 0.5 ×（1 + 1% × 怪物比角色高的等級）。</summary>
    public static double DefenseCut(int magicDef, int levelDiff) => magicDef * 0.5 * (1 + 0.01 * Math.Max(0, levelDiff));

    /// <summary>一下的傷害範圍（捨去小數，最少 1）。</summary>
    public static (long Min, long Max) Damage(MageStats s, int magicDef, int levelDiff, double element)
    {
        double cut = DefenseCut(magicDef, levelDiff);
        long One(double matkTerm)
        {
            double basic = (Math.Pow(s.Matk, 2) + matkTerm) / 300 + 0.5 * s.Int;
            double d = (basic * s.SkillAttack / 100 * s.Crash * element - cut) * s.Amplify;
            return Math.Max(1, (long)Math.Floor(d));
        }
        return (One(s.Matk * 1000.0 * 0.9 * s.Mastery), One(s.Matk * 1000.0));
    }

    /// <summary>
    /// 打 <paramref name="hits"/> 下的傷害加總 ≥ 血量的機率（0–1）。每一下是最小到最大之間的整數、機率相同、彼此獨立，
    /// 加總的分布用卷積精確計算（前綴和，每次 O(長度)）。
    /// </summary>
    public static double KillChance(long min, long max, int hits, long hp)
    {
        if (hits <= 0) return 0;
        if (min > max) (min, max) = (max, min);
        if (hp <= hits * min) return 1;
        if (hp > hits * max) return 0;

        int w = (int)(max - min + 1);
        double inv = 1.0 / w;
        var dist = new double[w];
        Array.Fill(dist, inv);
        for (int h = 2; h <= hits; h++)
        {
            var prefix = new double[dist.Length + 1];
            for (int k = 0; k < dist.Length; k++)
                prefix[k + 1] = prefix[k] + dist[k];
            var next = new double[dist.Length + w - 1];
            for (int s = 0; s < next.Length; s++)
            {
                int a = Math.Max(0, s - (w - 1)), b = Math.Min(s, dist.Length - 1);
                if (a <= b)
                    next[s] = (prefix[b + 1] - prefix[a]) * inv;
            }
            dist = next;
        }
        double p = 0;
        for (long i = hp - hits * min; i < dist.Length; i++)
            p += dist[i];
        return Math.Clamp(p, 0, 1);
    }

    /// <summary>
    /// 最小傷害打 <paramref name="hits"/> 下就能打死（100% 打死）需要的魔攻。假設之後的 AP 都點智力，
    /// 魔攻和智力一起增加，所以智力 = 魔攻 − <paramref name="intGap"/>（原表固定 130，這裡用目前的魔攻 − 智力）。
    /// 解一元二次方程式後再用實際的傷害公式（含捨去小數）往上補到真的打得死。屬性免疫或打不死時回傳 null。
    /// </summary>
    public static int? RequiredMatk(MageStats s, long hp, int magicDef, int levelDiff, double element, int hits, int intGap)
    {
        if (element <= 0 || hits <= 0 || s.SkillAttack <= 0 || s.Amplify <= 0)
            return null;
        // 每下最少要打的量（扣魔防、乘魔激之前），換成「基礎值」需要多少
        double need = (hp / (hits * s.Amplify) + DefenseCut(magicDef, levelDiff)) / (s.SkillAttack / 100.0 * s.Crash * element);
        // (M² + 900×熟練度×M)/300 + 0.5×(M − gap) = need  →  M² + (900×熟練度 + 150)M − 300×(need + 0.5×gap) = 0
        double b = 900 * s.Mastery + 150, c = -300 * (need + 0.5 * intGap);
        int m = Math.Max(1, (int)Math.Ceiling((-b + Math.Sqrt(b * b - 4 * c)) / 2));
        for (int guard = 0; guard < 50; guard++, m++)
        {
            var (min, _) = Damage(s with { Matk = m, Int = Math.Max(0, m - intGap) }, magicDef, levelDiff, element);
            if (min * hits >= hp)
                return m;
        }
        return null;
    }
}
