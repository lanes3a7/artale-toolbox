using System.Globalization;
using System.Text.RegularExpressions;

using GameToolbox.Common;
using GameToolbox.Tools.ExpCalculator;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>電腦版狀態列讀到的等級與經驗值。</summary>
public readonly record struct PcHudValue(int Level, long Exp);

/// <summary>
/// 讀電腦版遊戲畫面下方狀態列右側（右下）的「EXP 3020477[53.13%]」。
/// <para>
/// 狀態列貼齊視窗左下角，整條等比例縮放，縮放倍率約為 min(視窗高 ÷ 1009, 視窗寬 ÷ 1789)：
/// 視窗夠寬時跟著高度縮放，視窗窄時跟著寬度縮放。所以直接算出 EXP 數字的位置裁那一小塊，不用辨識整個畫面。
/// 推算的位置讀不到時，再試其他倍率（記住成功的倍率，下次先試）。
/// </para>
/// <para>
/// 狀態列是固定的像素字型，先用範本比對（<see cref="HudGlyphReader"/>，字高 8 像素左右也讀得出來、只要幾毫秒）；
/// 讀不到再用 Windows OCR（放大、轉白底黑字，用幾種放大倍率與亮度門檻各讀一次）。所有讀值一起投票交叉比對。
/// </para>
/// <para>
/// 等級的橘色數字方塊 OCR 幾乎讀不出來，所以不讀等級，改用「經驗值 ÷ 百分比」對經驗表推算：
/// 例如 3020477 ÷ 53.13% ≈ 5,684,790，正好是 89 級升級所需經驗。百分比也順便驗證經驗值沒讀錯。
/// </para>
/// </summary>
public static class PcHudReader
{
    // 狀態列 1 倍大小時（實測 1919×1009 視窗）EXP 數字（不含「EXP」字樣）的位置，單位像素，從視窗左下角起算
    private const float RefLeft = 1009, RefTopFromBottom = 66, RefWidth = 232, RefHeight = 31;

    // 狀態列 1 倍大小時，視窗需要的高度與寬度
    private const float RefWindowHeight = 1009, RefWindowWidth = 1789;

    /// <summary>找不到時，把範圍小幅移動再試（1 倍大小時的像素）。</summary>
    private static readonly PointF[] Shifts =
    {
        new(0, 0), new(0, -6), new(0, 6), new(-15, 0), new(15, 0),
    };

    /// <summary>各讀一次的（放大後字高, 亮度門檻），依實測準確度排序。</summary>
    private static readonly (int Height, int Threshold)[] Passes =
    {
        (60, 150), (80, 150), (40, 150), (80, 190), (60, 190), (60, 130), (40, 170),
    };

    private const int MinVotes = 2;

    private static float? _lastScale;
    private static int _lastShift;

    /// <param name="previous">上一次讀到的值；有的話先假設等級沒變或只升了一兩級，百分比讀不全時也能判斷。</param>
    public static async Task<PcHudValue?> ReadAsync(Bitmap shot, PcHudValue? previous)
    {
        if (shot.Height < 200 || shot.Width < 300)
            return null;

        float byHeight = shot.Height / RefWindowHeight, byWidth = shot.Width / RefWindowWidth;
        var likely = new List<float>();
        if (_lastScale is float last) likely.Add(last);
        likely.Add(Math.Min(byHeight, byWidth));
        likely.Add(byHeight);
        likely.Add(byWidth);

        var tried = new List<float>();
        foreach (float scale in likely)
        {
            if (tried.Any(t => Math.Abs(t - scale) / scale < 0.01f)) continue;
            tried.Add(scale);
            if (await ReadAtScaleAsync(shot, scale, previous, quick: false) is { } value)
                return value;
        }

        // 都讀不到：在合理範圍內掃過其他倍率，每個倍率先快速看一眼像不像「數字[百分比]」
        for (float scale = 0.3f; scale <= 2.2f; scale *= 1.04f)
        {
            if (tried.Any(t => Math.Abs(t - scale) / scale < 0.02f)) continue;
            if (await ReadAtScaleAsync(shot, scale, previous, quick: true) is { } value)
                return value;
        }
        return null;
    }

    private static async Task<PcHudValue?> ReadAtScaleAsync(Bitmap shot, float scale, PcHudValue? previous, bool quick)
    {
        // 先試上次成功的位移；快速掃描時只試原位，且只用範本比對（不呼叫 Windows OCR）
        var order = quick ? new[] { 0 } : Enumerable.Range(0, Shifts.Length).OrderBy(i => i == _lastShift ? 0 : 1).ToArray();
        foreach (int i in order)
        {
            if (quick && Parse(HudGlyphReader.Read(shot, GlyphBoxAt(shot, scale, Shifts[i]))) is not { Percent: not null })
                continue;
            if (await ReadBoxAsync(shot, scale, Shifts[i], previous) is { } value)
            {
                _lastScale = scale;
                _lastShift = i;
                return value;
            }
        }
        return null;
    }

    /// <summary>給 Windows OCR 的範圍：只含數字。</summary>
    private static Rectangle BoxAt(Bitmap shot, float scale, PointF shift) =>
        Clip(shot, new RectangleF((RefLeft + shift.X) * scale, shot.Height - (RefTopFromBottom - shift.Y) * scale,
                                  RefWidth * scale, RefHeight * scale));

    /// <summary>給範本比對的範圍：左邊多含一點「EXP」字樣（比對時會略過），右邊留寬，數字變長也不會被切掉。</summary>
    private static Rectangle GlyphBoxAt(Bitmap shot, float scale, PointF shift) =>
        Clip(shot, new RectangleF((RefLeft - 19 + shift.X) * scale, shot.Height - (RefTopFromBottom - shift.Y) * scale,
                                  (RefWidth + 28) * scale, RefHeight * scale));

    private static Rectangle Clip(Bitmap shot, RectangleF r)
    {
        var box = Rectangle.Round(r);
        box.Intersect(new Rectangle(Point.Empty, shot.Size));
        return box;
    }

    /// <summary>範本比對的亮度門檻：各讀一次，只要幾毫秒。</summary>
    private static readonly float[] GlyphThresholds = { 0.5f, 0.4f, 0.6f };

    private static async Task<PcHudValue?> ReadBoxAsync(Bitmap shot, float scale, PointF shift, PcHudValue? previous)
    {
        var box = BoxAt(shot, scale, shift);
        if (box.Width < 20 || box.Height < 6)
            return null;
        var glyphBox = GlyphBoxAt(shot, scale, shift);

        var expVotes = new Dictionary<long, int>();
        var confirmed = new HashSet<PcHudValue>(); // 百分比對得上經驗表的讀值

        PcHudValue? Count(string text)
        {
            if (Parse(text) is not { } read)
                return null;
            expVotes[read.Exp] = expVotes.GetValueOrDefault(read.Exp) + 1;
            if (read.Percent is { } pct && InferLevel(read.Exp, pct, previous) is int level)
                confirmed.Add(new PcHudValue(level, read.Exp));
            // 百分比對得上、且同一個經驗值至少讀到兩次才採用
            foreach (var value in confirmed)
                if (expVotes.GetValueOrDefault(value.Exp) >= MinVotes)
                    return value;
            return null;
        }

        // 先用範本比對（快、字小也準），不夠再用 Windows OCR
        foreach (float threshold in GlyphThresholds)
            if (Count(HudGlyphReader.Read(shot, glyphBox, threshold)) is { } value)
                return value;
        foreach (var (height, threshold) in Passes)
            if (Count(await OcrReader.ReadBrightTextAsync(shot, box, height, threshold)) is { } value)
                return value;
        return null;
    }

    private static readonly Regex ExpPart = new(@"^[^\d]{0,4}?(\d{1,12})(.*)$", RegexOptions.Compiled);
    private static readonly Regex PercentPart = new(@"^(\d{1,3})[.,·・:](\d{2})", RegexOptions.Compiled);

    /// <summary>
    /// 從「3020477[53.13%]」取出經驗值與百分比文字。百分比讀不出來時 Percent 為 null。
    /// OCR 常把「[5」合成一個「阝」，這裡還原回來。
    /// </summary>
    public static (long Exp, decimal? Percent)? Parse(string raw)
    {
        string t = new(raw.Where(c => !char.IsWhiteSpace(c)).Select(c => c is >= '０' and <= '９' ? (char)(c - '０' + '0') : c).ToArray());
        var m = ExpPart.Match(t);
        if (!m.Success || !long.TryParse(m.Groups[1].Value, out long exp))
            return null;

        string rest = m.Groups[2].Value;
        string? pctText = rest.Length == 0 ? null
            : rest[0] == '阝' ? "5" + rest[1..]
            : "[【(〔{［|".Contains(rest[0]) ? rest[1..]
            : null;

        decimal? pct = null;
        if (pctText is not null && PercentPart.Match(pctText) is { Success: true } p)
            pct = decimal.Parse($"{p.Groups[1].Value}.{p.Groups[2].Value}", CultureInfo.InvariantCulture);
        return (exp, pct);
    }

    /// <summary>
    /// 找出「經驗值 ÷ 升級所需」符合畫面百分比的等級（無條件捨去或四捨五入到小數 2 位都算）。
    /// 有上一次的讀值時只考慮同級或升一、兩級；否則找全部等級，且必須只有一個符合。
    /// </summary>
    public static int? InferLevel(long exp, decimal percent, PcHudValue? previous)
    {
        if (previous is { } prev)
        {
            var near = new[] { prev.Level, prev.Level + 1, prev.Level + 2 }.Where(l => Matches(exp, percent, l)).ToList();
            if (near.Count == 1)
                return near[0];
            if (near.Count > 1)
                // 經驗值很小時（剛升級）幾個等級的百分比都是 0.00%：比上次少就當成升級
                return exp >= prev.Exp ? near[0] : near[1];
        }

        int? found = null;
        for (int level = ExpTable.MinLevel; level < ExpTable.MaxLevel; level++)
        {
            if (!Matches(exp, percent, level))
                continue;
            if (found is not null)
                return null; // 不只一個等級符合，無法判斷
            found = level;
        }
        return found;
    }

    private static bool Matches(long exp, decimal percent, int level)
    {
        long need = ExpTable.ToNext(level);
        if (need <= 0 || exp >= need)
            return false;
        decimal exact = exp * 100m / need;
        return Math.Floor(exact * 100) / 100 == percent || Math.Round(exact, 2) == percent;
    }
}
