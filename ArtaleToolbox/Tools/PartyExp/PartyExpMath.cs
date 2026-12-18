namespace ArtaleToolbox.Tools.PartyExp;

/// <summary>一個隊員：等級、經驗加倍的總和（例如活動 150% + hot time 200% = 3.5）、有沒有分到經驗。</summary>
public sealed record PartyShare(int Level, double Bonus, bool Effective);

/// <summary>
/// 組隊（吸趴）時每個人分到的經驗，算法照「光哥 artale 工具」的吸趴分頁：
/// <code>
/// 只有一個人分經驗：白字 = 怪物經驗 × (1 + 加倍)
/// 帶練者（第一個人，打怪的人）：白字 = 20% × 怪物經驗 + 80% × 怪物經驗 × 自己等級 ÷ 有效隊員等級總和 × (1 + 加倍)
/// 其他隊員：白字 = 80% × 怪物經驗 × 自己等級 ÷ 有效隊員等級總和 × (1 + 加倍)
/// 組隊經驗（黃字）= 白字 × (有效人數 − 1) × 10%
/// </code>
/// 每一步都捨去小數。帶練者固定拿的 20% 不吃加倍（同原表）。
/// 和原表不同：原表多人時帶練者漏算活動加倍、一個人時祈禱寫死 25%，這裡每個人都吃自己填的全部加倍。
/// 有效隊員是等級 ≥ 怪物等級 − 5 的人，其他人不分經驗、也不算進人數和等級總和。
/// </summary>
public static class PartyExpMath
{
    public const double PartyBonusPerMember = 0.10;
    public const double LeaderShare = 0.20;

    /// <summary>等級 ≥ 怪物等級 − 5 才分得到經驗；怪物等級不知道（0）時都算。</summary>
    public static bool IsEffective(int level, int monsterLevel) => level > 0 && (monsterLevel <= 0 || level >= monsterLevel - 5);

    /// <summary>每個人的白字、黃字（第一個是帶練者）；沒分到經驗的人是 0。</summary>
    public static (long White, long Yellow)[] Split(long monsterExp, IReadOnlyList<PartyShare> members)
    {
        var result = new (long, long)[members.Count];
        var effective = members.Select((m, i) => (m, i)).Where(x => x.m.Effective).ToList();
        if (monsterExp <= 0 || effective.Count == 0)
            return result;
        int n = effective.Count;
        double levelSum = effective.Sum(x => (double)x.m.Level);
        foreach (var (m, i) in effective)
        {
            double white = n == 1
                ? monsterExp * (1 + m.Bonus)
                : (i == 0 ? LeaderShare * monsterExp : 0) + (1 - LeaderShare) * monsterExp * (m.Level / levelSum) * (1 + m.Bonus);
            long w = Floor(white);
            result[i] = (w, Floor(w * (n - 1) * PartyBonusPerMember));
        }
        return result;
    }

    // 原表用 ROUNDDOWN；加一點點避免 0.1 這類小數的浮點誤差把整數捨成少 1
    private static long Floor(double v) => (long)Math.Floor(v + 1e-9);
}
