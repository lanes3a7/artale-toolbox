namespace ArtaleToolbox.Tools.ExpCalculator;

/// <summary>依練功效率估算升級時間與次數。</summary>
public static class ExpEstimate
{
    /// <summary>可選的時間間隔（分鐘）。</summary>
    public static readonly IReadOnlyList<int> Intervals = new[] { 2, 5, 10, 15, 30, 60 };

    public static string IntervalLabel(int minutes) => minutes == 60 ? "1 小時" : $"{minutes} 分鐘";

    /// <summary>所需分鐘數；效率為 0 或不需經驗時回傳 0。</summary>
    public static double Minutes(long remaining, long expPerInterval, int intervalMinutes) =>
        expPerInterval > 0 && remaining > 0 ? (double)remaining / expPerInterval * intervalMinutes : 0;

    /// <summary>需要練功幾次（每次 intervalMinutes 分鐘、獲得 expPerInterval 經驗），無條件進位。</summary>
    public static long Sessions(long remaining, long expPerInterval) =>
        expPerInterval > 0 && remaining > 0 ? (long)Math.Ceiling((double)remaining / expPerInterval) : 0;

    /// <summary>
    /// 以另一種時間間隔換算次數：先換成每分鐘效率，再看每次 otherInterval 分鐘需要幾次。
    /// </summary>
    public static long SessionsFor(long remaining, long expPerInterval, int intervalMinutes, int otherInterval)
    {
        if (expPerInterval <= 0 || remaining <= 0) return 0;
        double perMinute = (double)expPerInterval / intervalMinutes;
        return (long)Math.Ceiling(remaining / (perMinute * otherInterval));
    }

    /// <summary>把分鐘數格式化成「N 分鐘 / X 小時 Y 分鐘（約 x.x 小時）/ D 天 H 小時（約 d.d 天）」。</summary>
    public static string FormatDuration(double minutes)
    {
        if (!double.IsFinite(minutes) || minutes <= 0) return "—";
        long m = (long)Math.Ceiling(minutes);
        if (m < 60) return $"{m} 分鐘";
        double hours = m / 60.0;
        if (m < 1440)
        {
            long h = m / 60, rest = m % 60;
            return rest == 0 ? $"{h} 小時" : $"{h} 小時 {rest} 分鐘（約 {hours:0.0} 小時）";
        }
        long d = m / 1440, dh = m % 1440 / 60;
        return dh == 0 ? $"{d} 天" : $"{d} 天 {dh} 小時（約 {hours / 24:0.0} 天）";
    }
}
