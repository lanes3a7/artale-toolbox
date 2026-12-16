namespace ArtaleToolbox.Tools.AccCalculator;

public enum AttackType { Physical, Magical }

/// <param name="Acc1">命中率剛好 &gt; 0（約 1%）所需的命中（魔法為魔法命中）。</param>
/// <param name="Acc100">命中率 100% 所需的命中。</param>
/// <param name="Rate">實際命中率（0–100）。</param>
/// <param name="CharacterAcc">角色用於比較的命中值（物理＝命中；魔法＝智力/10＋幸運/10）。</param>
public readonly record struct AccResult(double Acc1, double Acc100, double Rate, double CharacterAcc);

/// <summary>
/// 命中率公式，參考 a2983456456/Maple-ACC-calculator（fork 自 MrSoupman/Maple-ACC-calculator，
/// 原為 MapleLegends 使用）。
/// </summary>
public static class AccMath
{
    /// <param name="mainStat">物理：命中；魔法：智力。</param>
    /// <param name="luk">只在魔法時使用。</param>
    public static AccResult Compute(AttackType type, int charLevel, int mainStat, int luk, int monLevel, int monAvoid)
    {
        int diff = Math.Max(0, monLevel - charLevel);
        double acc1, acc100, rate, charAcc;

        if (type == AttackType.Physical)
        {
            charAcc = mainStat;
            acc100 = (55.2 + 2.15 * diff) * (monAvoid / 15.0);
            acc1 = acc100 * 0.5 + 1;
            // 閃避 0 的怪：100% 命中需求為 0，原網站算出 Infinity 後夾到 100%，這裡直接給 100
            rate = acc100 <= 0 ? 100 : 100 * ((mainStat - acc100 * 0.5) / (acc100 * 0.5));
        }
        else
        {
            charAcc = Math.Floor(mainStat / 10.0) + Math.Floor(luk / 10.0);
            acc100 = Math.Floor((monAvoid + 1.0) * (1.0 + 0.04 * diff));
            acc1 = Math.Round(0.41 * acc100, MidpointRounding.AwayFromZero); // 與 JavaScript Math.round 一致（正數）
            double part = (charAcc - acc1 + 1) / (acc100 - acc1 + 1);
            if (part > 1) part = 1;
            rate = (-0.7011618132 * part * part + 1.702139835 * part) * 100;
        }

        rate = Math.Clamp(rate, 0, 100);
        return new AccResult(acc1, acc100, rate, charAcc);
    }

    public const int MaxCharLevel = 200;

    /// <summary>物理：每升一級得 5 點能力值，每點敏捷 +0.8 命中，全點敏捷每級 +4 命中。</summary>
    public const int AccPerLevelAllDex = 4;

    /// <summary>魔法：每升一級得 5 點能力值，全點智力每級 +5 智力（魔法命中＝智力÷10 無條件捨去，約每 2 級 +1）。</summary>
    public const int IntPerLevelAllInt = 5;

    /// <summary>
    /// 從目前等級往上找第一個能 100% 命中的等級；200 級內達不到回傳 null。
    /// 角色等級越高，與怪物的等級差越小，需要的命中就越少（追平怪物等級後不再減少）。
    /// </summary>
    /// <param name="mainStatPerLevel">每升一級 mainStat 增加多少（物理為命中、魔法為智力）；0 表示維持目前數值。</param>
    public static int? LevelFor100(AttackType type, int charLevel, int mainStat, int luk, int monLevel, int monAvoid, int mainStatPerLevel = 0)
    {
        for (int level = charLevel; level <= MaxCharLevel; level++)
        {
            int main = mainStat + mainStatPerLevel * (level - charLevel);
            if (Compute(type, level, main, luk, monLevel, monAvoid).Rate >= 100)
                return level;
        }
        return null;
    }
}
