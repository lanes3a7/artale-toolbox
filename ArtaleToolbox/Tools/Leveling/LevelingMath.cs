namespace ArtaleToolbox.Tools.Leveling;

/// <summary>一招技能：每段倍率（1 = 100%）、段數、平均每次打到幾隻。</summary>
public readonly record struct Skill(string Name, double Percent, int Lines, double Targets);

/// <summary>比較用的怪物。<paramref name="HitRate"/> 是角色對這隻怪的命中率（0–1），等級與迴避只用來算命中率。</summary>
public readonly record struct Target(string Name, long Hp, long Exp, int PhysDef, int Level = 0, int Avoid = 0, double HitRate = 1);

/// <summary>角色表攻（能力值視窗上的最小、最大傷害）與暴擊。CritRate、CritDamage 用 0–1 的比例。</summary>
public readonly record struct Stats(double Min, double Max, double CritRate, double CritDamage)
{
    /// <summary>表攻等比例縮放到最大值為 <paramref name="max"/>（攻擊力、屬性提高時最小與最大大致等比例變動）。</summary>
    public Stats ScaledTo(double max) => this with { Min = Max > 0 ? Min * max / Max : 0, Max = max };
}

/// <summary>一招打一種怪的結果：平均幾次攻擊打死、每次攻擊的經驗。打不動時 Attacks 為 +∞、ExpPerAttack 為 0。</summary>
public readonly record struct KillResult(double Attacks, double ExpPerAttack)
{
    public bool CanKill => !double.IsInfinity(Attacks);
}

/// <summary>
/// 有效輸出經驗比較：模擬每段傷害浮動、每段獨立暴擊與怪物防禦扣減，算出打死一隻要幾次攻擊、每次攻擊拿多少經驗。
/// <para>
/// 防禦採 Artale 實測（2026-12，鋼之肥肥、石巨人）：表攻範圍整段往下平移固定的量（最大、最小扣一樣多），
/// 扣除量 = 物防 × <see cref="DefenseRate"/>（捨去小數），扣完最少 1。係數 0.55 還在驗證中。
/// 技能倍率與暴擊在扣防禦之前套用（沿用原本的網頁版算法；先後順序尚未實測）。
/// </para>
/// </summary>
public static class LevelingMath
{
    public const double DefenseRate = 0.55;
    public const double DefenseBreak = 0.8; // 防禦消除：怪物防禦 −20%
    private const int MaxAttacks = 3000;    // 超過這麼多次還打不死就當作打不動

    /// <summary>每段扣掉的傷害。</summary>
    public static int Reduction(double physDef) => (int)Math.Floor(physDef * DefenseRate);

    public static int Reduction(Target t, bool defenseBreak) =>
        Reduction(defenseBreak ? t.PhysDef * DefenseBreak : t.PhysDef);

    /// <summary>一段傷害：基礎傷害 × 倍率，捨去小數後扣防禦，最少 1。</summary>
    public static long Hit(double baseDamage, double multiplier, int reduction) =>
        Math.Max(1, (long)Math.Floor(baseDamage * multiplier) - reduction);

    /// <summary>連打到最高傷害都只剩 1，視為打不動。</summary>
    public static bool Hopeless(Stats s, Skill k, int reduction) =>
        Math.Floor(s.Max * (k.Percent + s.CritDamage)) - reduction <= 1 && Math.Floor(s.Max * k.Percent) - reduction <= 1;

    /// <summary>模擬 <paramref name="trials"/> 隻怪，回傳平均幾次攻擊打死一隻。</summary>
    public static KillResult Simulate(Target t, Skill k, Stats s, bool defenseBreak, int trials, Random rng)
    {
        int reduction = Reduction(t, defenseBreak);
        if (t.Hp <= 0 || t.HitRate <= 0 || Hopeless(s, k, reduction))
            return new KillResult(double.PositiveInfinity, 0);
        // 平均每次攻擊的傷害太低時（要打幾千下），不用模擬也知道打不動
        if (t.Hp / Math.Max(1e-9, ExpectedHit(s, k, reduction) * k.Lines * t.HitRate) > MaxAttacks)
            return new KillResult(double.PositiveInfinity, 0);

        double lo = s.Min, span = s.Max - s.Min, crit = k.Percent + s.CritDamage;
        long total = 0;
        for (int i = 0; i < trials; i++)
        {
            long hp = t.Hp;
            int attacks = 0;
            while (hp > 0)
            {
                attacks++;
                for (int line = 0; line < k.Lines && hp > 0; line++)
                {
                    double b = lo + rng.NextDouble() * span;
                    hp -= Hit(b, rng.NextDouble() < s.CritRate ? crit : k.Percent, reduction);
                }
                if (attacks > MaxAttacks)
                    return new KillResult(double.PositiveInfinity, 0);
            }
            total += attacks;
        }
        // 命中率是獨立的乘區：打不中的攻擊不造成傷害，平均要多打 1 / 命中率 倍
        double avg = (double)total / trials / t.HitRate;
        return new KillResult(avg, t.Exp / avg * k.Targets);
    }

    /// <summary>每段的平均傷害（含暴擊），直接用公式算，沒有模擬誤差。</summary>
    public static double ExpectedHit(Stats s, Skill k, int reduction) =>
        (1 - s.CritRate) * ExpectedLine(s.Min, s.Max, k.Percent, reduction)
        + s.CritRate * ExpectedLine(s.Min, s.Max, k.Percent + s.CritDamage, reduction);

    /// <summary>基礎傷害在 [min, max] 均勻分布時，max(1, 基礎 × 倍率 − 扣除量) 的平均（忽略捨去小數）。</summary>
    public static double ExpectedLine(double min, double max, double multiplier, int reduction)
    {
        double lo = min * multiplier, hi = max * multiplier, floorAt = reduction + 1;
        if (hi - lo < 1e-9)
            return Math.Max(1, lo - reduction);
        if (floorAt <= lo)
            return (lo + hi) / 2 - reduction;
        if (floorAt >= hi)
            return 1;
        return ((floorAt - lo) + ((hi - reduction) * (hi - reduction) - 1) / 2) / (hi - lo);
    }

    /// <summary>
    /// 換怪門檻：表攻等比例調整，最大表攻從 <paramref name="fromMax"/> 到 <paramref name="toMax"/>（共 <paramref name="points"/> 點），
    /// 每次攻擊經驗最高的怪換人時的最大表攻。<paramref name="bothSkills"/> 為 true 時每隻怪取兩招中較好的一招。
    /// </summary>
    public static IReadOnlyList<(int Max, int From, int To)> Thresholds(
        IReadOnlyList<Target> targets, Skill s1, Skill s2, Stats stats, bool defenseBreak, bool bothSkills,
        double fromMax, double toMax, int points = 400, int trials = 1200, CancellationToken cancel = default)
    {
        int MaxAt(int i) => (int)Math.Round(fromMax + (toMax - fromMax) * i / (points - 1));
        var best = new int[points];
        Parallel.For(0, points, new ParallelOptions { CancellationToken = cancel },
            () => new Random(),
            (index, _, rng) =>
            {
                var st = stats.ScaledTo(MaxAt(index));
                int bi = -1;
                double bx = -1;
                for (int i = 0; i < targets.Count; i++)
                {
                    double x = Simulate(targets[i], s1, st, defenseBreak, trials, rng).ExpPerAttack;
                    if (bothSkills)
                        x = Math.Max(x, Simulate(targets[i], s2, st, defenseBreak, trials, rng).ExpPerAttack);
                    if (x > bx)
                    {
                        bx = x;
                        bi = i;
                    }
                }
                best[index] = bi;
                return rng;
            },
            _ => { });

        // 兩隻怪很接近時模擬誤差會讓結果來回跳，取前後 5 點中出現最多的怪來平滑
        var smooth = new int[best.Length];
        for (int i = 0; i < best.Length; i++)
            smooth[i] = best.Skip(Math.Max(0, i - 2)).Take(Math.Min(best.Length, i + 3) - Math.Max(0, i - 2))
                .GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key == best[i] ? 0 : 1).First().Key;

        var changes = new List<(int, int, int)>();
        for (int i = 1; i < smooth.Length; i++)
            if (smooth[i] != smooth[i - 1])
                changes.Add((MaxAt(i), smooth[i - 1], smooth[i]));
        return changes;
    }
}
