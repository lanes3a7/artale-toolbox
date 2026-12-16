using ArtaleToolbox.Tools.ExpCalculator;

namespace ArtaleToolbox.Tools.ExpTracker;

/// <summary>一次讀到的等級與目前經驗。</summary>
public readonly record struct ExpReading(DateTime Time, int Level, long Exp)
{
    /// <summary>從 1 級 0 經驗起算的累計經驗，跨等級也能直接相減。</summary>
    public long Total => ExpTable.Cumulative(Level) + Exp;
}

public enum SessionState { Idle, Running, Paused }

/// <summary>
/// 經驗效率的統計：開始後每讀到一次經驗就更新。
/// 暫停期間的經驗與時間都不算；繼續後以下一次讀值為新起點，前面累積的照樣保留。
/// </summary>
public sealed class ExpSession
{
    private long _doneGain;          // 之前各段（暫停前）累積的經驗
    private TimeSpan _doneTime;      // 之前各段累積的時間
    private DateTime? _segmentStart; // 這一段開始計時的時間（按下開始／繼續的時間）
    private ExpReading? _segmentBase; // 這一段的起點讀值；開始後第一次讀到時設定

    public SessionState State { get; private set; } = SessionState.Idle;

    /// <summary>最後一次讀到的值（不論是否在計時中）。</summary>
    public ExpReading? Last { get; private set; }

    /// <summary>計時中而且已經有起點讀值，可以算效率。</summary>
    public bool HasBaseline => State == SessionState.Running ? _segmentBase is not null : _doneTime > TimeSpan.Zero;

    public void Start(DateTime now)
    {
        if (State == SessionState.Running)
            return;
        State = SessionState.Running;
        _segmentStart = now;
        _segmentBase = null; // 等下一次讀值當起點
    }

    public void Pause(DateTime now)
    {
        if (State != SessionState.Running)
            return;
        if (_segmentBase is { } b && Last is { } last)
        {
            _doneGain += last.Total - b.Total;
            _doneTime += last.Time - b.Time;
        }
        _segmentStart = null;
        _segmentBase = null;
        State = SessionState.Paused;
    }

    public void Reset()
    {
        State = SessionState.Idle;
        _doneGain = 0;
        _doneTime = TimeSpan.Zero;
        _segmentStart = null;
        _segmentBase = null;
    }

    /// <summary>
    /// 加入一次讀值。等級倒退或一次跳超過 2 級多半是讀錯，略過並回傳 false。
    /// 同等級經驗變少是死亡扣經驗，照實計入。
    /// </summary>
    public bool Add(ExpReading reading)
    {
        if (Last is { } prev && (reading.Level < prev.Level || reading.Level > prev.Level + 2))
            return false;
        Last = reading;
        if (State == SessionState.Running && _segmentBase is null)
            _segmentBase = reading;
        return true;
    }

    /// <summary>已獲得的經驗（扣掉死亡損失）。</summary>
    public long Gained => _doneGain + (_segmentBase is { } b && Last is { } last && State == SessionState.Running ? last.Total - b.Total : 0);

    /// <summary>算效率用的時間：起點讀值到最後一次讀值（不含暫停）。</summary>
    public TimeSpan MeasuredTime => _doneTime + (_segmentBase is { } b && Last is { } last && State == SessionState.Running ? last.Time - b.Time : TimeSpan.Zero);

    /// <summary>畫面上的計時：按下開始到現在（不含暫停），每秒更新。</summary>
    public TimeSpan Elapsed(DateTime now) => _doneTime + (_segmentStart is { } s && State == SessionState.Running ? now - s : TimeSpan.Zero);

    /// <summary>每小時經驗；量測時間太短（不到 1 秒）時為 null。</summary>
    public double? PerHour => MeasuredTime.TotalSeconds >= 1 ? Gained / MeasuredTime.TotalHours : null;

    /// <summary>每 10 分鐘經驗（畫面顯示用）。</summary>
    public double? PerTenMinutes => PerHour / 6;

    /// <summary>每 10 分鐘經驗佔目前等級升級所需的百分比。</summary>
    public double? PercentPerTenMinutes => PerTenMinutes is double p && Last is { } last && ExpTable.ToNext(last.Level) is > 0 and var need
        ? p / need * 100 : null;

    /// <summary>目前等級的經驗百分比。</summary>
    public double? CurrentPercent => Last is { } last && ExpTable.ToNext(last.Level) is > 0 and var need
        ? last.Exp * 100.0 / need : null;

    /// <summary>照目前效率還要多久升級；效率不是正的時為 null。</summary>
    public TimeSpan? TimeToLevel
    {
        get
        {
            if (PerHour is not double ph || ph <= 0 || Last is not { } last)
                return null;
            long need = ExpTable.ToNext(last.Level) - last.Exp;
            return need <= 0 ? TimeSpan.Zero : TimeSpan.FromHours(Math.Min(need / ph, 24 * 999));
        }
    }
}
