using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

public enum RespawnPhase
{
    Idle,       // 尚未按過重置
    Counting,   // 正在倒數某一次重生
    Overdue,    // 所有啟用的重生時間都已過
}

/// <param name="Stage">第幾次重生（1 起算）；Idle 時為 0，Overdue 時為最後一次的編號。</param>
/// <param name="Start">這一段倒數的起點（上一次重生時間點，第一段為 0）。</param>
/// <param name="Target">此次重生的時間點（從重置起算的秒數）。</param>
public readonly record struct RespawnState(RespawnPhase Phase, int Stage, double Start, double Target, double Remaining, bool IsWarning)
{
    /// <summary>這一段剩餘的比例（1 = 剛開始，0 = 到點），給進度圈使用。</summary>
    public double Fraction => Phase == RespawnPhase.Counting && Target > Start
        ? Math.Clamp(Remaining / (Target - Start), 0, 1)
        : 0;
}

/// <summary>純計算：給定重置後經過秒數，算出目前第幾次重生、剩餘秒數與是否該轉紅。</summary>
public static class RespawnClock
{
    public static RespawnState Compute(double? elapsedSeconds, Settings s)
    {
        if (elapsedSeconds is not double elapsed)
            return new RespawnState(RespawnPhase.Idle, 0, 0, 0, 0, false);

        var times = s.EnabledRespawnTimes();
        for (int i = 0; i < times.Count; i++)
        {
            if (elapsed < times[i])
            {
                double remaining = times[i] - elapsed;
                double start = i == 0 ? 0 : times[i - 1];
                return new RespawnState(RespawnPhase.Counting, i + 1, start, times[i], remaining, remaining <= s.WarnSeconds);
            }
        }

        return new RespawnState(RespawnPhase.Overdue, times.Count, times[^1], times[^1], 0, true);
    }
}
