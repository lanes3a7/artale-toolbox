using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Text.Json;

using ArtaleToolbox.Tools.ExpTracker;

// 經驗值條讀取的測試圖庫。
// 每張來源截圖（images/，正確答案在 cases.json）產生多種變形，逐一用 PcHudReader 讀，統計：
//   正確、讀不到（安全失敗）、讀錯（最嚴重，必須是 0）。
// 用法：dotnet run -c Release [--quick] [--diag] [--out 結果.txt]；--perf 量連續讀取的時間與 CPU

string root = AppContext.BaseDirectory;
while (!File.Exists(Path.Combine(root, "cases.json"))) root = Path.GetDirectoryName(root)!;
var cases = JsonSerializer.Deserialize<List<Case>>(File.ReadAllText(Path.Combine(root, "cases.json")))!;
bool quick = args.Contains("--quick");

// --perf：連續讀同一張原圖（位置已記住、帶上一次讀值，跟經驗效率連續擷取一樣），量每次讀取的時間與 CPU
if (args.Contains("--perf"))
{
    var proc = Process.GetCurrentProcess();
    foreach (var c in cases)
    {
        using var img = new Bitmap(Path.Combine(root, "images", c.File));
        PcHudReader.ForgetPosition();
        var prev = await PcHudReader.ReadAsync(img, null); // 第一次：要找位置
        const int n = 30;
        var cpu0 = proc.TotalProcessorTime;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < n; i++)
            prev = await PcHudReader.ReadAsync(img, prev) ?? prev;
        sw.Stop();
        proc.Refresh();
        var cpu = proc.TotalProcessorTime - cpu0;
        var sw2 = Stopwatch.StartNew();
        for (int i = 0; i < n; i++) HudLocator.Find(img);
        Console.WriteLine($"  找狀態條 {sw2.Elapsed.TotalMilliseconds / n:0.0} ms");
        if (HudLocator.Find(img) is { } bb)
        {
            var box = Rectangle.Round(new RectangleF(bb.ExpLeft + 23 * bb.ScaleX, bb.ExpTop - 29 * bb.ScaleY, 260 * bb.ScaleX, 31 * bb.ScaleY));
            var sw3 = Stopwatch.StartNew(); List<HudGlyphReader.Token> tk = new();
            for (int i = 0; i < n; i++) tk = HudGlyphReader.ReadTokens(img, box, 0.5f, (int)Math.Round(23 * bb.ScaleX), Math.Max(1, (int)Math.Round(1.5 * bb.ScaleX)));
            var t1 = sw3.Elapsed.TotalMilliseconds / n; sw3.Restart();
            for (int i = 0; i < n; i++) PcHudReader.Decode(tk, null);
            Console.WriteLine($"  範本比對 {t1:0.0} ms  候選組合 {sw3.Elapsed.TotalMilliseconds / n:0.0} ms  「{string.Concat(tk.Select(t => t.Best))}」");
        }
        Console.WriteLine($"{c.File,-22} 每次 {sw.Elapsed.TotalMilliseconds / n,6:0.0} ms  CPU {cpu.TotalMilliseconds / n,6:0.0} ms  讀值 {prev}");

        // 讀不到時（狀態列被擋住、讀取畫面）：連續讀的那邊已記住位置與上次讀值，量這次讀取花多久
        using var hidden = new Bitmap(img);
        using (var g = Graphics.FromImage(hidden))
            g.FillRectangle(Brushes.DimGray, 0, hidden.Height * 80 / 100, hidden.Width, hidden.Height);
        const int m = 3;
        proc.Refresh();
        cpu0 = proc.TotalProcessorTime;
        sw.Restart();
        for (int i = 0; i < m; i++)
            await PcHudReader.ReadAsync(hidden, prev);
        sw.Stop();
        proc.Refresh();
        Console.WriteLine($"{"  讀不到時",-20} 每次 {sw.Elapsed.TotalMilliseconds / m,6:0.0} ms  CPU {(proc.TotalProcessorTime - cpu0).TotalMilliseconds / m,6:0.0} ms");
    }
    return 0;
}
bool diag = args.Contains("--diag"); // 失敗時印出找到的狀態條與讀到的字
string? outFile = args.SkipWhile(a => a != "--out").Skip(1).FirstOrDefault();

var variants = Variants(quick).ToList();
var results = new List<Result>();
var total = Stopwatch.StartNew();
foreach (var c in cases)
{
    using var source = new Bitmap(Path.Combine(root, "images", c.File));
    foreach (var v in variants)
    {
        using var img = v.Make(source);
        PcHudReader.ForgetPosition(); // 每張都從頭找，不沿用上一張的倍率
        var sw = Stopwatch.StartNew();
        PcHudValue? read;
        try { read = await PcHudReader.ReadAsync(img, null); }
        catch (Exception ex) { Console.Error.WriteLine($"{c.File} {v.Name}: {ex.Message}"); read = null; }
        sw.Stop();
        var outcome = read is null ? Outcome.None
            : read.Value.Level == c.Level && read.Value.Exp == c.Exp ? Outcome.Ok : Outcome.Wrong;
        string? detail = null;
        if (diag && outcome != Outcome.Ok)
        {
            if (HudLocator.Find(img) is { } b)
            {
                var box = Rectangle.Round(new RectangleF(b.ExpLeft + 23 * b.ScaleX, b.ExpTop - 29 * b.ScaleY, 260 * b.ScaleX, 31 * b.ScaleY));
                detail = $"條 x{b.ExpLeft} y{b.ExpTop} 倍率 {b.ScaleX:0.000}/{b.ScaleY:0.000} 字「{HudGlyphReader.Read(img, box)}」 候選 {Candidates(HudGlyphReader.ReadTokens(img, box, 0.5f, (int)Math.Round(23 * b.ScaleX), Math.Max(1, (int)Math.Round(1.5 * b.ScaleX))))}";
            }
            else detail = "找不到狀態條";
        }
        results.Add(new Result(c.File, v.Group, v.Name, img.Width, img.Height, outcome, read, sw.ElapsedMilliseconds, detail));
        Console.Write(outcome switch { Outcome.Ok => ".", Outcome.None => "-", _ => "X" });
    }
}
Console.WriteLine();

var sb = new StringBuilder();
sb.AppendLine($"經驗值條讀取測試：{results.Count} 張，{total.Elapsed.TotalSeconds:0.0} 秒");
sb.AppendLine();
sb.AppendLine($"{"分組",-12}{"張數",6}{"正確",6}{"讀不到",8}{"讀錯",6}{"正確率",8}{"平均ms",8}");
foreach (var g in results.GroupBy(r => r.Group))
    Line(g.Key, g.ToList());
Line("全部", results);
sb.AppendLine();
sb.AppendLine("失敗明細（- 讀不到、X 讀錯）：");
foreach (var r in results.Where(r => r.Outcome != Outcome.Ok))
    sb.AppendLine($"  {(r.Outcome == Outcome.Wrong ? "X" : "-")} {r.File,-20} {r.Variant,-26} {r.W}×{r.H}" +
                  (r.Read is { } v ? $"  讀成 Lv.{v.Level} {v.Exp}" : "") + (r.Detail is { } d ? "  " + d : ""));
Console.Write(sb);
if (outFile is not null) File.WriteAllText(outFile, sb.ToString());
return results.Any(r => r.Outcome == Outcome.Wrong) ? 2 : 0;

void Line(string name, List<Result> rs)
{
    int ok = rs.Count(r => r.Outcome == Outcome.Ok), none = rs.Count(r => r.Outcome == Outcome.None), wrong = rs.Count(r => r.Outcome == Outcome.Wrong);
    sb.AppendLine($"{name,-12}{rs.Count,6}{ok,6}{none,8}{wrong,6}{ok * 100.0 / rs.Count,7:0}%{rs.Average(r => r.Ms),8:0}");
}

// ───────────── 變形 ─────────────

// 每個數字列出分數差 0.2 以內的候選，例如 7(1-.04)
static string Candidates(List<HudGlyphReader.Token> tokens) => string.Concat(tokens.Select(t =>
    t.IsDigit && t.Options.Count > 1 && t.Options[0].Score - t.Options[1].Score < 0.2
        ? $"{t.Best}({t.Options[1].Label}-{t.Options[0].Score - t.Options[1].Score:.00})"
        : t.Best.ToString()));

static IEnumerable<Variant> Variants(bool quick)
{
    var scales = quick ? new[] { 0.4, 0.6, 1.0, 1.5 } : new[] { 0.35, 0.4, 0.45, 0.5, 0.55, 0.6, 0.7, 0.85, 1.0, 1.25, 1.5, 2.0 };
    var modes = new (string Name, InterpolationMode Mode)[]
    {
        ("平滑", InterpolationMode.HighQualityBicubic),
        ("雙線性", InterpolationMode.Bilinear),
        ("最近鄰", InterpolationMode.NearestNeighbor),
    };
    // 1. 等比縮放（不同解析度、不同縮放演算法）
    foreach (var s in scales)
        foreach (var (mn, m) in modes)
            yield return new("等比縮放", $"×{s} {mn}", src => Resize(src, s, s, m));

    // 2. 非等比拉伸（遊戲以固定解析度算圖再被拉到視窗大小）
    foreach (var s in quick ? new[] { 1.0 } : new[] { 0.6, 1.0 })
        foreach (var (sx, sy) in new[] { (0.85, 1.0), (1.15, 1.0), (1.3, 1.0), (1.0, 0.85), (1.0, 1.15) })
            yield return new("非等比拉伸", $"×{s} 寬{sx} 高{sy}", src => Resize(src, s * sx, s * sy, InterpolationMode.HighQualityBicubic));

    // 3. 低解析度算圖再放大（字邊糊掉）
    foreach (var (lo, up) in quick ? new[] { (0.5, 1.0) } : new[] { (0.5, 1.0), (0.6, 1.0), (0.7, 1.0), (0.5, 0.75) })
        yield return new("低解析放大", $"×{lo}→×{up}", src =>
        {
            using var small = Resize(src, lo, lo, InterpolationMode.HighQualityBicubic);
            return Resize(small, up / lo, up / lo, InterpolationMode.Bilinear);
        });

    // 4. 模糊、JPEG 壓縮（截圖、串流畫面）
    foreach (var s in quick ? new[] { 1.0 } : new[] { 0.6, 1.0 })
    {
        yield return new("模糊", $"×{s} 模糊1px", src => { using var r = Resize(src, s, s, InterpolationMode.HighQualityBicubic); return Blur(r); });
        yield return new("JPEG", $"×{s} JPEG q50", src => { using var r = Resize(src, s, s, InterpolationMode.HighQualityBicubic); return Jpeg(r, 50); });
    }
}

static Bitmap Resize(Bitmap src, double sx, double sy, InterpolationMode mode)
{
    var dst = new Bitmap(Math.Max(1, (int)Math.Round(src.Width * sx)), Math.Max(1, (int)Math.Round(src.Height * sy)), PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(dst);
    g.InterpolationMode = mode;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    using var attr = new ImageAttributes();
    attr.SetWrapMode(WrapMode.TileFlipXY); // 邊緣不要混到透明
    g.DrawImage(src, new Rectangle(0, 0, dst.Width, dst.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attr);
    return dst;
}

/// <summary>3×3 平均模糊。</summary>
static Bitmap Blur(Bitmap src)
{
    var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
    var r = new Rectangle(0, 0, src.Width, src.Height);
    var sd = src.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
    var dd = dst.LockBits(r, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
    var sp = new byte[sd.Stride * src.Height];
    var dp = new byte[dd.Stride * src.Height];
    System.Runtime.InteropServices.Marshal.Copy(sd.Scan0, sp, 0, sp.Length);
    for (int y = 0; y < src.Height; y++)
    for (int x = 0; x < src.Width; x++)
    for (int c = 0; c < 4; c++)
    {
        int sum = 0, n = 0;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int yy = y + dy, xx = x + dx;
            if (yy < 0 || xx < 0 || yy >= src.Height || xx >= src.Width) continue;
            sum += sp[yy * sd.Stride + xx * 4 + c]; n++;
        }
        dp[y * dd.Stride + x * 4 + c] = (byte)(sum / n);
    }
    System.Runtime.InteropServices.Marshal.Copy(dp, 0, dd.Scan0, dp.Length);
    src.UnlockBits(sd);
    dst.UnlockBits(dd);
    return dst;
}

static Bitmap Jpeg(Bitmap src, long quality)
{
    var codec = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
    using var p = new EncoderParameters(1);
    p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
    var ms = new MemoryStream();
    src.Save(ms, codec, p);
    ms.Position = 0;
    using var decoded = new Bitmap(ms);
    return new Bitmap(decoded);
}

record Case(string File, int Level, long Exp, string Note);
record Variant(string Group, string Name, Func<Bitmap, Bitmap> Make);
record Result(string File, string Group, string Variant, int W, int H, Outcome Outcome, PcHudValue? Read, long Ms, string? Detail);
enum Outcome { Ok, None, Wrong }
