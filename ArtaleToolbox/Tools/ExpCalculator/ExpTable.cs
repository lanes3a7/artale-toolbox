namespace ArtaleToolbox.Tools.ExpCalculator;

/// <summary>
/// Artale 等級經驗值表（1–200 級）。
/// 公式參考 artale-tools.archie-design.app 的經驗值計算機（該站標示最後驗證 2026-08-08），
/// 遊戲改版可能造成差異，請以遊戲內為準。
/// </summary>
public static class ExpTable
{
    public const int MinLevel = 1;
    public const int MaxLevel = 200;

    private static readonly long[] ToNextTable = BuildToNext();
    private static readonly long[] CumulativeTable = BuildCumulative(ToNextTable);

    /// <summary>從 level 升到 level+1 所需經驗；200 級（或超出範圍）回傳 0。</summary>
    public static long ToNext(int level) => level < MinLevel || level >= MaxLevel ? 0 : ToNextTable[level];

    /// <summary>從 1 級 0 經驗累積到「剛升上 level」所需的總經驗。</summary>
    public static long Cumulative(int level) => level <= MinLevel ? 0 : level > MaxLevel ? CumulativeTable[MaxLevel] : CumulativeTable[level];

    /// <summary>從目前等級與目前經驗升到目標等級還需要的經驗（不會小於 0）。</summary>
    public static long Remaining(int currentLevel, long currentExp, int targetLevel) =>
        Math.Max(0, Cumulative(targetLevel) - Cumulative(currentLevel) - currentExp);

    private static long[] BuildToNext()
    {
        var t = new long[MaxLevel + 1];
        for (int lv = 1; lv < MaxLevel; lv++)
            t[lv] = Formula(lv, lv > 1 ? t[lv - 1] : 0);
        return t;
    }

    private static long Formula(int lv, long previous)
    {
        long n = lv;
        if (lv <= 2) return 2 * n * n + 13 * n;
        if (lv <= 5) return 4 * n * n + 7 * n;
        if (lv <= 50)
            return lv % 3 == 0
                ? (n * n * n * n + 57 * n * n) / 9
                : (n * n * n * n + 55 * n * n - 56) / 9;
        return (long)Math.Floor(1.0548 * previous); // 與原站 JavaScript 相同的倍精度浮點運算
    }

    private static long[] BuildCumulative(long[] toNext)
    {
        var c = new long[MaxLevel + 1];
        for (int lv = 2; lv <= MaxLevel; lv++)
            c[lv] = c[lv - 1] + toNext[lv - 1];
        return c;
    }
}
