using System.Globalization;
using System.Text.RegularExpressions;

using GameToolbox.Common;
using GameToolbox.Tools.ExpCalculator;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>電腦版狀態列讀到的等級與經驗值。</summary>
public readonly record struct PcHudValue(int Level, long Exp);

/// <summary>
/// 讀電腦版遊戲畫面左下角狀態列的「EXP 3020477[53.13%]」。
/// <para>
/// 狀態列的大小隨視窗高度等比例縮放，EXP 數字固定在「x ≈ 1.0 × 高、y ≈ 0.94 × 高」附近，所以直接裁那一塊，
/// 不用辨識整個畫面。狀態列是細窄的像素字，直接 OCR 常讀錯，改成放大、轉白底黑字，用幾種放大倍率與亮度門檻各讀一次交叉比對。
/// </para>
/// <para>
/// 等級的橘色數字方塊 OCR 幾乎讀不出來，所以不讀等級，改用「經驗值 ÷ 百分比」對經驗表推算：
/// 例如 3020477 ÷ 53.13% ≈ 5,684,790，正好是 89 級升級所需經驗。百分比也順便驗證經驗值沒讀錯。
/// </para>
/// </summary>
public static class PcHudReader
{
    /// <summary>EXP 數字（不含「EXP」字樣）的範圍，以畫面高度為單位，從左上角起算。</summary>
    private static readonly RectangleF ExpBox = new(1.0f, 0.935f, 0.23f, 0.031f);

    /// <summary>找不到時，把範圍小幅移動再試（視窗邊框、比例略有不同時）。</summary>
    private static readonly PointF[] Shifts =
    {
        new(0, 0), new(0, -0.006f), new(0, 0.006f), new(-0.015f, 0), new(0.015f, 0),
    };

    /// <summary>各讀一次的（放大後字高, 亮度門檻），依實測準確度排序。</summary>
    private static readonly (int Height, int Threshold)[] Passes =
    {
        (60, 150), (80, 150), (40, 150), (80, 190), (60, 190), (60, 130), (40, 170),
    };

    private const int MinVotes = 2;

    private static int _lastShift;

    /// <param name="previous">上一次讀到的值；有的話先假設等級沒變或只升了一兩級，百分比讀不全時也能判斷。</param>
    public static async Task<PcHudValue?> ReadAsync(Bitmap shot, PcHudValue? previous)
    {
        if (shot.Height < 200)
            return null;

        // 先試上次成功的位置
        var order = Enumerable.Range(0, Shifts.Length).OrderBy(i => i == _lastShift ? 0 : 1).ToList();
        foreach (int i in order)
        {
            var box = BoxAt(shot, Shifts[i]);
            if (await ReadBoxAsync(shot, box, previous) is { } value)
            {
                _lastShift = i;
                return value;
            }
        }
        return null;
    }

    private static Rectangle BoxAt(Bitmap shot, PointF shift)
    {
        float h = shot.Height;
        var r = Rectangle.Round(new RectangleF((ExpBox.X + shift.X) * h, (ExpBox.Y + shift.Y) * h, ExpBox.Width * h, ExpBox.Height * h));
        r.Intersect(new Rectangle(Point.Empty, shot.Size));
        return r;
    }

    private static async Task<PcHudValue?> ReadBoxAsync(Bitmap shot, Rectangle box, PcHudValue? previous)
    {
        if (box.Width < 20 || box.Height < 6)
            return null;

        var expVotes = new Dictionary<long, int>();
        var confirmed = new Dictionary<PcHudValue, int>(); // 百分比對得上經驗表的讀值
        foreach (var (height, threshold) in Passes)
        {
            string text = await OcrReader.ReadBrightTextAsync(shot, box, height, threshold);
            if (Parse(text) is not { } read)
                continue;

            expVotes[read.Exp] = expVotes.GetValueOrDefault(read.Exp) + 1;
            if (read.Percent is { } pct && InferLevel(read.Exp, pct, previous) is int level)
            {
                var value = new PcHudValue(level, read.Exp);
                confirmed[value] = confirmed.GetValueOrDefault(value) + 1;
            }

            // 百分比對得上、且同一個經驗值至少讀到兩次才採用
            foreach (var (value, _) in confirmed)
                if (expVotes.GetValueOrDefault(value.Exp) >= MinVotes)
                    return value;
        }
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
