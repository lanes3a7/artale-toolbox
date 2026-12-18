using System.Globalization;
using System.Text.RegularExpressions;

using ArtaleToolbox.Common;
using ArtaleToolbox.Tools.ExpCalculator;

namespace ArtaleToolbox.Tools.ExpTracker;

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
/// 在這之前先直接找 HP／MP／EXP 三條狀態條（<see cref="HudLocator"/>）：找得到就從 EXP 條的位置與大小算出數字的位置，
/// 不受視窗比例、UI 縮放、非等比拉伸影響；找不到才用上面的版面推算。
/// </para>
/// <para>
/// 狀態列是固定的像素字型，先用範本比對（<see cref="HudGlyphReader"/>，字高 8 像素左右也讀得出來、只要幾毫秒）；
/// 每個數字保留最像的幾個候選，組合出符合經驗表的答案（見 <see cref="Decode"/>），某個字讀錯時仍能救回來。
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

    /// <summary>範本比對至少看到這麼多個數字，才值得再用 Windows OCR 讀。</summary>
    private const int MinDigitsForOcr = 3;

    private static float? _lastScale;
    private static int _lastShift;
    // 上次讀成功時找到的狀態條與截圖大小：截圖大小沒變就直接用，省下每次找狀態條的時間
    private static (Size Shot, HudBars Bars)? _lastBars;

    /// <summary>忘記上次成功的倍率與位移（換了來源視窗時）。</summary>
    public static void ForgetPosition()
    {
        _lastScale = null;
        _lastShift = 0;
        _lastBars = null;
    }

    /// <param name="previous">上一次讀到的值；有的話先假設等級沒變或只升了一兩級，百分比讀不全時也能判斷。</param>
    public static async Task<PcHudValue?> ReadAsync(Bitmap shot, PcHudValue? previous)
    {
        if (shot.Height < 200 || shot.Width < 300)
            return null;

        var frame = new Frame(previous);
        HudBars? cached = _lastBars is { } lb && lb.Shot == shot.Size ? lb.Bars : null;
        if (cached is { } c && await ReadAtBarsAsync(shot, c, frame) is { } quick)
            return quick;
        if (HudLocator.Find(shot) is { } bars && bars != cached && await ReadAtBarsAsync(shot, bars, frame) is { } found)
        {
            _lastBars = (shot.Size, bars);
            return found;
        }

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
            if (await ReadAtScaleAsync(shot, scale, frame, quick: false) is { } value)
                return value;
        }

        // 都讀不到：在合理範圍內掃過其他倍率，每個倍率先快速看一眼像不像「數字[百分比]」
        for (float scale = 0.3f; scale <= 2.2f; scale *= 1.04f)
        {
            if (tried.Any(t => Math.Abs(t - scale) / scale < 0.02f)) continue;
            if (await ReadAtScaleAsync(shot, scale, frame, quick: true) is { } value)
                return value;
        }
        return null;
    }

    /// <summary>
    /// 同一張截圖的讀取狀態：上一次的讀值，以及這張圖目前讀出過的合理經驗值。
    /// 讀出過兩個不同的合理經驗值（不同位置、門檻各讀出一個）表示有字讀不準，這張圖就不採用任何答案。
    /// </summary>
    private sealed class Frame(PcHudValue? previous)
    {
        public PcHudValue? Previous { get; } = previous;
        public HashSet<long> Seen { get; } = new();
        public bool Conflicted => Seen.Count > 1;
    }

    private static async Task<PcHudValue?> ReadAtScaleAsync(Bitmap shot, float scale, Frame frame, bool quick)
    {
        // 先試上次成功的位移；快速掃描時只試原位，且只用範本比對（不呼叫 Windows OCR）
        var order = quick ? new[] { 0 } : Enumerable.Range(0, Shifts.Length).OrderBy(i => i == _lastShift ? 0 : 1).ToArray();
        foreach (int i in order)
        {
            if (quick && Parse(HudGlyphReader.Read(shot, GlyphBoxAt(shot, scale, Shifts[i]))) is not { Percent: not null })
                continue;
            if (await ReadBoxAsync(shot, BoxAt(shot, scale, Shifts[i]), GlyphBoxAt(shot, scale, Shifts[i]), scale, frame) is { } value)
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

    /// <summary>
    /// 依找到的 EXP 條讀數字。1 倍大小時數字在 EXP 條上緣往上 29 像素、左端往右 42 像素，寬 232、高 31。
    /// 水平、垂直倍率不同（視窗被拉伸）時，先把那一塊縮放回正常比例再讀，範本比對才對得上。
    /// </summary>
    private static async Task<PcHudValue?> ReadAtBarsAsync(Bitmap shot, HudBars bars, Frame frame)
    {
        float sx = bars.ScaleX, sy = bars.ScaleY;
        var glyph = new RectangleF(bars.ExpLeft + 23 * sx, bars.ExpTop - 29 * sy, 260 * sx, 31 * sy);
        var ocr = new RectangleF(bars.ExpLeft + 42 * sx, bars.ExpTop - 29 * sy, 232 * sx, 31 * sy);

        if (sx == sy)
        {
            foreach (float dy in BarShifts)
            {
                var g = Clip(shot, Offset(glyph, dy * sy));
                if (await ReadBoxAsync(shot, Clip(shot, Offset(ocr, dy * sy)), g, sy, frame) is { } value)
                    return value;
            }
            return null;
        }

        // 拉伸過：裁下數字附近（上下多留位移的空間），水平縮放 sy/sx 倍成正常比例
        var area = Clip(shot, RectangleF.Inflate(glyph, 0, 4 * sy));
        if (area.Width < 10 || area.Height < 5)
            return null;
        float fx = sy / sx;
        using var fixedImg = new Bitmap(Math.Max(1, (int)Math.Round(area.Width * fx)), area.Height);
        using (var gr = Graphics.FromImage(fixedImg))
        {
            gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            gr.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            gr.DrawImage(shot, new Rectangle(0, 0, fixedImg.Width, fixedImg.Height), area, GraphicsUnit.Pixel);
        }
        RectangleF ToFixed(RectangleF r) => new((r.X - area.X) * fx, r.Y - area.Y, r.Width * fx, r.Height);
        foreach (float dy in BarShifts)
        {
            var g = Clip(fixedImg, Offset(ToFixed(glyph), dy * sy));
            if (await ReadBoxAsync(fixedImg, Clip(fixedImg, Offset(ToFixed(ocr), dy * sy)), g, sy, frame) is { } value)
                return value;
        }
        // 拉伸不多時，原圖的字仍可能對得上範本（量到的倍率有誤差時，校正反而變形）
        if (await ReadBoxAsync(shot, Clip(shot, ocr), Clip(shot, glyph), sx, frame) is { } raw)
            return raw;
        return null;
    }

    /// <summary>依 EXP 條推算的位置已經很準，只上下微調（1 倍大小時的像素）。</summary>
    private static readonly float[] BarShifts = { 0, -3, 3 };

    private static RectangleF Offset(RectangleF r, float dy) => new(r.X, r.Y + dy, r.Width, r.Height);

    /// <param name="scale">狀態列的水平倍率；用來找數字的起點（「EXP」字樣右邊），並檢查前面的字沒漏掉。</param>
    private static async Task<PcHudValue?> ReadBoxAsync(Bitmap shot, Rectangle box, Rectangle glyphBox, float scale, Frame frame)
    {
        var previous = frame.Previous;
        if (box.Width < 20 || box.Height < 6)
            return null;

        var expVotes = new Dictionary<long, int>();
        var confirmed = new HashSet<PcHudValue>(); // 百分比對得上經驗表的讀值

        // 百分比對得上、且同一個經驗值至少讀到兩次才採用；
        // 這張圖讀出過兩個不同的合理答案（不同位置或亮度門檻各讀出一個）表示有字沒讀準，寧可這次讀不到
        PcHudValue? Accepted()
        {
            foreach (var value in confirmed)
                frame.Seen.Add(value.Exp);
            if (frame.Conflicted)
                return null;
            foreach (var value in confirmed)
                if (expVotes.GetValueOrDefault(value.Exp) >= MinVotes)
                    return value;
            return null;
        }

        // 範本比對的範圍從「EXP」的「P」中間開始；1 倍大小時 P 的右緣在 20、第一個數字從 23 開始（中間只有 3 像素的縫）。
        // 第一個數字離這裡太遠表示前面漏了字
        float digitStart = 23 * scale;
        bool StartsRight(IReadOnlyList<HudGlyphReader.Token> tokens) =>
            tokens.FirstOrDefault(t => t.IsDigit) is { } first && Math.Abs(first.X - digitStart) <= 9 * scale;

        PcHudValue? Count(string text)
        {
            if (Parse(text) is not { } read)
                return null;
            expVotes[read.Exp] = expVotes.GetValueOrDefault(read.Exp) + 1;
            if (read.Percent is { } pct && InferLevel(read.Exp, pct, previous) is int level)
                confirmed.Add(new PcHudValue(level, read.Exp));
            return Accepted();
        }

        // 先用範本比對（快、字小也準）：組合候選字找出符合經驗表的答案，不夠再用 Windows OCR
        if (frame.Conflicted)
            return null;
        int digitsSeen = 0;
        foreach (float threshold in GlyphThresholds)
        {
            var tokens = HudGlyphReader.ReadTokens(shot, glyphBox, threshold, (int)Math.Round(digitStart), Math.Max(1, (int)Math.Round(1.5 * scale)));
            digitsSeen = Math.Max(digitsSeen, tokens.Count(t => t.IsDigit));
            if (!StartsRight(tokens))
                continue;
            if (Decode(tokens, previous) is { } decoded)
            {
                expVotes[decoded.Exp] = expVotes.GetValueOrDefault(decoded.Exp) + 1;
                confirmed.Add(decoded);
                if (Accepted() is { } value)
                    return value;
            }
            else if (Count(new string(tokens.Select(t => t.Best).ToArray())) is { } value)
                return value;
        }
        // 範本比對連幾個像數字的東西都沒看到：這裡沒有 EXP 數字（被擋住、讀取畫面、位置不對），OCR 也讀不出來。
        // 跳過 OCR 省下大部分時間：讀不到時原本一次要 0.3～0.9 秒，大多花在這裡
        if (digitsSeen < MinDigitsForOcr)
            return null;
        foreach (var (height, threshold) in Passes)
            if (Count(await OcrReader.ReadBrightTextAsync(shot, box, height, threshold)) is { } value)
                return value;
        return null;
    }

    // 候選字：分數比最像的字低不到 Margin 才拿來試；組合太多時放棄（多半是畫面不對）
    private const double Margin = 0.12;
    private const int MaxCombos = 256;
    // 有兩個以上的答案都符合經驗表時，最好的要比第二好的高出這麼多分才採用，否則寧可讀不到
    private const double Decisive = 0.05;

    /// <summary>
    /// 從範本比對的候選字組出答案：每個數字試最像的幾個字，留下「經驗值 ÷ 升級所需 = 畫面百分比」的組合，取總分最高的。
    /// 例如百分比的某個字讀錯，最像的組合對不上經驗表，第二像的字就能救回來。
    /// <para>
    /// 注意百分比只到小數 2 位：Lv.89 的 0.01% 約 568 經驗，經驗值最後兩、三位讀錯也可能一樣符合。
    /// 所以有不同答案都符合、分數又差不多時不採用（讀不到比讀錯好）。
    /// </para>
    /// </summary>
    internal static PcHudValue? Decode(IReadOnlyList<HudGlyphReader.Token> tokens, PcHudValue? previous)
    {
        if (tokens.Count == 0)
            return null;
        var options = tokens.Select(t => t.IsDigit
            ? t.Options.Where(o => o.Score >= t.Options[0].Score - Margin).Take(3).ToList()
            : new List<(char Label, double Score)> { (t.Best, 0) }).ToList();

        // 組合太多時，先拿掉分差最大的候選
        long Combos() => options.Aggregate(1L, (n, o) => n * o.Count);
        while (Combos() > MaxCombos)
        {
            var widest = options.Where(o => o.Count > 1).OrderByDescending(o => o[0].Score - o[^1].Score).First();
            widest.RemoveAt(widest.Count - 1);
        }

        int bracket = tokens.ToList().FindIndex(t => t.Best == '[');
        var best = new Dictionary<PcHudValue, double>();
        var chars = new char[options.Count];
        void Walk(int i, double score)
        {
            if (i == options.Count)
            {
                if (Parse(new string(chars)) is { Percent: { } pct } read && InferLevel(read.Exp, pct, previous) is int level
                    && LowDigitsUnchanged(level))
                {
                    var value = new PcHudValue(level, read.Exp);
                    if (!best.TryGetValue(value, out double old) || score > old)
                        best[value] = score;
                }
                return;
            }
            foreach (var (label, s) in options[i])
            {
                chars[i] = label;
                Walk(i + 1, score + s);
            }
        }
        // 經驗值的末幾位改了也不影響百分比（Lv.89 的 0.01% 約 568），百分比驗證不了，這幾位只能用最像的字
        bool LowDigitsUnchanged(int level)
        {
            if (bracket < 0)
                return true;
            double unverifiable = ExpTable.ToNext(level) / 10000.0; // 0.01% 的經驗量
            double place = 1;
            for (int i = bracket - 1; i >= 0 && place * 10 <= unverifiable * 2; i--, place *= 10)
                if (tokens[i].IsDigit && chars[i] != tokens[i].Best)
                    return false;
            return true;
        }

        Walk(0, 0);

        var ranked = best.OrderByDescending(kv => kv.Value).ToList();
        if (ranked.Count == 0)
            return null;
        if (ranked.Count > 1 && ranked[0].Value - ranked[1].Value < Decisive)
            return null;
        return ranked[0].Key;
    }

    private static readonly Regex ExpPart = new(@"^[^\d]{0,4}?(\d{1,12})(.*)$", RegexOptions.Compiled);
    private static readonly Regex PercentPart = new(@"^(\d{1,3})[.,·・:](\d{2})", RegexOptions.Compiled);
    // 小數點很小，字被壓扁時常常不見：「[6481%]」當成 64.81%（反正之後要對經驗表，讀錯會被擋下）
    private static readonly Regex PercentNoDot = new(@"^(\d{1,2})(\d{2})[%\]）)]", RegexOptions.Compiled);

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
        if (pctText is not null)
        {
            var p = PercentPart.Match(pctText);
            if (!p.Success)
                p = PercentNoDot.Match(pctText);
            if (p.Success)
                pct = decimal.Parse($"{p.Groups[1].Value}.{p.Groups[2].Value}", CultureInfo.InvariantCulture);
        }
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
            {
                // 經驗值很小時（剛升級）幾個等級的百分比都是 0.00%：沒比上次少就是同級，比上次少就當成只升一級。
                // 不能取「第二個候選」：原等級剛好對不上時候選是 [升一級, 升兩級]，第二個會多算一級。
                if (exp >= prev.Exp && near.Contains(prev.Level))
                    return prev.Level;
                return near.Where(l => l > prev.Level).DefaultIfEmpty(near[0]).Min();
            }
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
