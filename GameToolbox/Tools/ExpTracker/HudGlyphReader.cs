using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>
/// 不經 Windows OCR，直接用範本比對讀狀態列的「3020477[53.13%]」。
/// <para>
/// 狀態列是固定的像素字型，只是隨視窗等比例縮放，所以：找出文字所在的列 → 依空白欄切出每個字（黏在一起的依寬度切開）→
/// 把 <see cref="HudFont"/> 的範本縮放成同樣大小比對，選最像的。字高 8 像素左右也讀得出來（Windows OCR 這麼小時常讀錯），
/// 而且只要幾毫秒。
/// </para>
/// </summary>
internal static class HudGlyphReader
{
    private const string Digits = "0123456789";
    private const double DigitWidthRatio = 0.62; // 數字寬 ÷ 數字高（約略）

    private sealed record Blob(int X, int Y, int W, int H, float[,] Img)
    {
        public List<Blob>? Parts { get; init; } // 太寬、可能是兩個字黏在一起時，切開的結果
    }

    /// <summary>
    /// 讀到的一個字：標點（「.」「[」「]」「%」）只有一個確定的字；數字附上依相似度排序的候選，
    /// 讓呼叫端在最像的字組不出合理答案時，試第二、第三像的字（見 <see cref="PcHudReader"/> 的解碼）。
    /// </summary>
    /// <param name="X">這個字左端在讀取範圍內的位置（像素）。</param>
    public sealed record Token(char Best, IReadOnlyList<(char Label, double Score)> Options, int X)
    {
        public static Token Fixed(char c, int x) => new(c, new[] { (c, 1.0) }, x);
        public bool IsDigit => char.IsDigit(Best);
    }

    /// <summary>讀 region 內的文字，回傳例如「3020477[53.13%]」；找不到文字回傳空字串。</summary>
    /// <param name="threshold">0～1，亮度（拉開對比後）超過多少算文字。</param>
    public static string Read(Bitmap source, Rectangle region, float threshold = 0.5f) =>
        new(ReadTokens(source, region, threshold).Select(t => t.Best).ToArray());

    /// <summary>同 <see cref="Read"/>，但每個數字附上候選與相似度。</summary>
    /// <param name="digitStart">
    /// 已知第一個數字在 region 內的左端位置（像素）時傳入：左邊的「EXP」字樣直接丟掉，
    /// 和第一個數字黏在一起（模糊、放大時常見）的也從這裡切開，不必靠字的大小猜哪裡開始是數字。
    /// </param>
    /// <param name="window">數字起點的誤差範圍（像素），只在這個範圍內找切點。</param>
    public static List<Token> ReadTokens(Bitmap source, Rectangle region, float threshold = 0.5f, int? digitStart = null, int window = 1)
    {
        var tokens = new List<Token>();
        region.Intersect(new Rectangle(Point.Empty, source.Size));
        if (region.Width < 10 || region.Height < 5)
            return tokens;

        float[,] v = Normalized(source, region);
        int h = v.GetLength(0), w = v.GetLength(1);

        // 文字所在的列：有亮點、但不是整條亮線（上方分隔線、下方經驗值條）的最長連續範圍
        var rowHasText = new bool[h];
        for (int y = 0; y < h; y++)
        {
            int on = 0;
            for (int x = 0; x < w; x++) if (v[y, x] > threshold) on++;
            rowHasText[y] = on > 0 && on < w * 0.5;
        }
        var (r0, r1) = LongestRun(rowHasText);
        if (r1 - r0 < 4)
            return tokens;

        var blobs = Segment(v, r0, r1, threshold);
        if (digitStart is int ds)
            blobs = CutAtDigitStart(blobs, ds, window, threshold);
        if (blobs.Count == 0)
            return tokens;
        double dh = DigitHeight(blobs, r1 - r0);
        blobs = blobs.Select(b => SplitIfWide(b, dh, threshold)).ToList();

        int start = digitStart is not null ? 0 // 已依位置去掉「EXP」字樣
            : blobs.FindIndex(b => b.H >= 0.7 * dh && b.H <= 1.2 * dh && b.W <= dh); // 略過前面的「EXP」字樣與邊框
        if (start < 0)
            return tokens;

        bool openBracket = false;
        foreach (var b in blobs.Skip(start))
        {
            if (b.H <= 0.35 * dh)
                tokens.Add(Token.Fixed('.', b.X));
            else if (b.H >= dh + 1 && b.H >= 1.08 * dh && b.W <= 0.45 * dh)
            {
                tokens.Add(Token.Fixed(openBracket ? ']' : '[', b.X));
                openBracket = true;
            }
            else if (b.Parts is { } parts)
            {
                double percentScore = Rank(b.Img, "%")[0].Score;
                var digits = parts.Select(p => Rank(p.Img, Digits)).ToList();
                if (percentScore > digits.Average(d => d[0].Score))
                    tokens.Add(Token.Fixed('%', b.X));
                else
                    tokens.AddRange(digits.Select((d, k) => new Token(d[0].Label, d, parts[k].X)));
            }
            else
            {
                var ranked = Rank(b.Img, Digits);
                tokens.Add(new Token(ranked[0].Label, ranked, b.X));
            }
        }
        return tokens;
    }

    /// <summary>轉亮度並拉開對比：第 20 百分位（底色）→ 0，第 99.5 百分位（白字）→ 1。</summary>
    private static float[,] Normalized(Bitmap source, Rectangle region)
    {
        using var crop = source.Clone(region, PixelFormat.Format32bppArgb);
        var data = crop.LockBits(new Rectangle(Point.Empty, crop.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int w = crop.Width, h = crop.Height;
        var lum = new float[h, w];
        var all = new float[w * h];
        try
        {
            var px = new byte[data.Stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * data.Stride + x * 4;
                float l = px[i + 2] * 0.299f + px[i + 1] * 0.587f + px[i] * 0.114f;
                lum[y, x] = l;
                all[y * w + x] = l;
            }
        }
        finally
        {
            crop.UnlockBits(data);
        }

        Array.Sort(all);
        float lo = all[(int)((all.Length - 1) * 0.20)], hi = all[(int)((all.Length - 1) * 0.995)];
        float range = Math.Max(hi - lo, 1);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            lum[y, x] = Math.Clamp((lum[y, x] - lo) / range, 0, 1);
        return lum;
    }

    private static (int Start, int End) LongestRun(bool[] flags)
    {
        (int, int) best = (0, 0);
        for (int i = 0; i < flags.Length;)
        {
            if (!flags[i]) { i++; continue; }
            int s = i;
            while (i < flags.Length && flags[i]) i++;
            if (i - s > best.Item2 - best.Item1) best = (s, i);
        }
        return best;
    }

    /// <summary>在文字列範圍內，依整欄都沒有亮點的空白切出每一塊。</summary>
    private static List<Blob> Segment(float[,] v, int r0, int r1, float threshold)
    {
        int w = v.GetLength(1);
        var colOn = new bool[w];
        for (int x = 0; x < w; x++)
            for (int y = r0; y < r1 && !colOn[x]; y++)
                colOn[x] = v[y, x] > threshold;

        var blobs = new List<Blob>();
        for (int x = 0; x < w;)
        {
            if (!colOn[x]) { x++; continue; }
            int s = x;
            while (x < w && colOn[x]) x++;
            if (Crop(v, s, x, r0, r1, threshold) is { } blob)
                blobs.Add(blob);
        }
        return blobs;
    }

    /// <summary>取欄 [x0,x1) 的內容，上下裁到有亮點的列為止。</summary>
    private static Blob? Crop(float[,] v, int x0, int x1, int r0, int r1, float threshold)
    {
        int top = -1, bottom = -1;
        for (int y = r0; y < r1; y++)
        {
            bool any = false;
            for (int x = x0; x < x1 && !any; x++) any = v[y, x] > threshold;
            if (!any) continue;
            if (top < 0) top = y;
            bottom = y;
        }
        if (top < 0)
            return null;
        int bw = x1 - x0, bh = bottom - top + 1;
        var img = new float[bh, bw];
        for (int y = 0; y < bh; y++)
            for (int x = 0; x < bw; x++)
                img[y, x] = v[top + y, x0 + x];
        return new Blob(x0, top, bw, bh, img);
    }

    /// <summary>丟掉數字起點左邊的塊；跨過起點的塊（「P」和「3」黏在一起）從起點附近墨水最少的欄切開。</summary>
    private static List<Blob> CutAtDigitStart(List<Blob> blobs, int start, int window, float threshold)
    {
        var kept = new List<Blob>();
        foreach (var b in blobs)
        {
            if (b.X + b.W <= start - window)
                continue; // 整塊都在「EXP」字樣
            if (b.X >= start - window)
            {
                kept.Add(b);
                continue;
            }
            int lo = Math.Max(1, start - window - b.X), hi = Math.Min(b.W - 1, start + window - b.X);
            if (hi < lo)
                continue;
            int cut = lo;
            double least = double.MaxValue;
            for (int x = lo; x <= hi; x++)
            {
                double ink = 0;
                for (int y = 0; y < b.H; y++) ink += b.Img[y, x];
                if (ink < least) { least = ink; cut = x; }
            }
            if (Crop(b.Img, cut, b.W, 0, b.H, threshold) is { } piece)
                kept.Add(piece with { X = b.X + piece.X, Y = b.Y + piece.Y });
        }
        return kept;
    }

    /// <summary>數字的高度：取高度在合理範圍內的塊的中位數。</summary>
    private static double DigitHeight(List<Blob> blobs, int band)
    {
        var hs = blobs.Where(b => b.H > 0.4 * band && b.H < 0.95 * band).Select(b => b.H).OrderBy(x => x).ToList();
        return hs.Count > 0 ? hs[hs.Count / 2] : band * 0.6;
    }

    /// <summary>比一個數字寬很多的塊，可能是兩個字黏在一起（字小時常見），從墨水最少的欄切開備用。「%」本來就寬，分類時再比較。</summary>
    private static Blob SplitIfWide(Blob b, double dh, float threshold)
    {
        double digitW = DigitWidthRatio * dh;
        if (b.W < 1.55 * digitW || b.H > 1.25 * dh)
            return b;

        int parts = Math.Max(2, (int)Math.Round(b.W / digitW));
        var ink = new float[b.W];
        for (int x = 0; x < b.W; x++)
            for (int y = 0; y < b.H; y++)
                ink[x] += b.Img[y, x];

        var edges = new List<int> { 0 };
        for (int k = 1; k < parts; k++)
        {
            int c = (int)Math.Round((double)b.W * k / parts);
            int lo = Math.Max(1, c - 2), hi = Math.Min(b.W - 1, c + 2), best = lo;
            for (int x = lo; x <= hi; x++) if (ink[x] < ink[best]) best = x;
            edges.Add(best);
        }
        edges.Add(b.W);

        var pieces = new List<Blob>();
        for (int i = 0; i + 1 < edges.Count; i++)
        {
            if (edges[i + 1] <= edges[i]) continue;
            if (Crop(b.Img, edges[i], edges[i + 1], 0, b.H, threshold) is { } p)
                pieces.Add(p with { X = b.X + p.X, Y = b.Y + p.Y });
        }
        return pieces.Count >= 2 ? b with { Parts = pieces } : b;
    }

    /// <summary>
    /// 把每個範本縮放成與 img 同樣大小，算相關係數；寬高比差太多的扣分。
    /// 回傳每個字（同一字有多個範本時取最高分）依分數由高到低排序。
    /// </summary>
    private static List<(char Label, double Score)> Rank(float[,] img, string allowed)
    {
        int h = img.GetLength(0), w = img.GetLength(1);
        var best = new Dictionary<char, double>();
        foreach (var t in HudFont.Templates)
        {
            if (!allowed.Contains(t.Label)) continue;
            double expectedW = (double)t.Width * h / t.Height;
            double score = Correlation(img, Resize(t, w, h)) - 0.5 * Math.Abs(expectedW - w) / Math.Max(w, expectedW);
            if (!best.TryGetValue(t.Label, out double old) || score > old) best[t.Label] = score;
        }
        return best.Select(kv => (kv.Key, kv.Value)).OrderByDescending(x => x.Value).ToList();
    }

    /// <summary>以面積平均縮放範本（放大、縮小都適用）。</summary>
    private static float[,] Resize(HudFont.Glyph t, int w, int h)
    {
        var r = new float[h, w];
        double sx = (double)t.Width / w, sy = (double)t.Height / h;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double x0 = x * sx, x1 = x0 + sx, y0 = y * sy, y1 = y0 + sy;
            double sum = 0, area = 0;
            for (int ty = (int)y0; ty < Math.Min(t.Height, (int)Math.Ceiling(y1)); ty++)
            {
                double oy = Math.Min(y1, ty + 1) - Math.Max(y0, ty);
                if (oy <= 0) continue;
                for (int tx = (int)x0; tx < Math.Min(t.Width, (int)Math.Ceiling(x1)); tx++)
                {
                    double ox = Math.Min(x1, tx + 1) - Math.Max(x0, tx);
                    if (ox <= 0) continue;
                    sum += t.Pixels[ty * t.Width + tx] / 255.0 * ox * oy;
                    area += ox * oy;
                }
            }
            r[y, x] = area > 0 ? (float)(sum / area) : 0;
        }
        return r;
    }

    private static double Correlation(float[,] a, float[,] b)
    {
        int h = a.GetLength(0), w = a.GetLength(1);
        double ma = 0, mb = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) { ma += a[y, x]; mb += b[y, x]; }
        ma /= w * h; mb /= w * h;
        double ab = 0, aa = 0, bb = 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double da = a[y, x] - ma, db = b[y, x] - mb;
            ab += da * db; aa += da * da; bb += db * db;
        }
        return ab / (Math.Sqrt(aa * bb) + 1e-6);
    }
}
