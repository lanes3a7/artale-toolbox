using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace ArtaleToolbox.Common;

/// <summary>以 Windows 內建 OCR 辨識畫面上的數字。小區塊會先放大（原尺寸常常辨識不到）。</summary>
public static class OcrReader
{
    /// <summary>小區塊放大到約這個高度（像素）再辨識；實測高 30 像素左右的格子放大 3 倍最穩。</summary>
    private const double TargetCellHeight = 96;
    private static OcrEngine? _engine;

    /// <summary>此電腦是否有可用的 OCR 語言。</summary>
    public static bool IsAvailable => Engine is not null;

    private static OcrEngine? Engine =>
        _engine ??= OcrEngine.TryCreateFromUserProfileLanguages()
                    ?? (OcrEngine.AvailableRecognizerLanguages.Count > 0
                        ? OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0])
                        : null);

    /// <summary>辨識 source 中 region（像素座標）的文字。</summary>
    /// <param name="variant">影像處理方式；同一格用不同方式讀，OCR 出錯的地方會不一樣，可交叉比對。</param>
    public static async Task<string> ReadAsync(Bitmap source, Rectangle region, CellVariant variant = CellVariant.Smooth)
    {
        var engine = Engine ?? throw new InvalidOperationException("這台電腦沒有可用的 OCR 辨識語言（設定 → 時間與語言 → 語言，新增繁體中文或英文）。");
        region.Intersect(new Rectangle(Point.Empty, source.Size));
        if (region.Width < 2 || region.Height < 2)
            return "";

        double target = variant == CellVariant.Large ? TargetCellHeight * 1.5 : TargetCellHeight;
        double upscale = Math.Clamp(target / region.Height, 1.5, variant == CellVariant.Large ? 7.0 : 5.0); // 字很小時放大更多
        using var scaled = new Bitmap((int)(region.Width * upscale), (int)(region.Height * upscale), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (variant is CellVariant.Contrast or CellVariant.InvertedBlue)
            {
                using var gray = ToContrastGray(source, region, invertedBlue: variant == CellVariant.InvertedBlue);
                g.DrawImage(gray, new Rectangle(Point.Empty, scaled.Size), new Rectangle(Point.Empty, gray.Size), GraphicsUnit.Pixel);
            }
            else
            {
                g.DrawImage(source, new Rectangle(Point.Empty, scaled.Size), region, GraphicsUnit.Pixel);
            }
        }

        using var bitmap = ToSoftwareBitmap(scaled);
        var result = await engine.RecognizeAsync(bitmap);
        return result.Text;
    }

    /// <summary>
    /// 深色底上的亮字專用：放大到字高約 targetHeight 像素後，亮度 ≥ threshold 的變黑、其餘變白，四周留白再辨識。
    /// 遊戲狀態列的細窄像素字直接辨識常把數字讀錯，轉成白底黑字後準很多。回傳未經 Normalize 的原始文字。
    /// </summary>
    public static async Task<string> ReadBrightTextAsync(Bitmap source, Rectangle region, double targetHeight, int threshold)
    {
        var engine = Engine ?? throw new InvalidOperationException("這台電腦沒有可用的 OCR 辨識語言（設定 → 時間與語言 → 語言，新增繁體中文或英文）。");
        region.Intersect(new Rectangle(Point.Empty, source.Size));
        if (region.Width < 2 || region.Height < 2)
            return "";

        double scale = targetHeight / region.Height;
        int w = Math.Max(1, (int)(region.Width * scale)), h = Math.Max(1, (int)(region.Height * scale));
        int pad = (int)(targetHeight * 0.6);
        using var scaled = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(source, new Rectangle(0, 0, w, h), region, GraphicsUnit.Pixel);
        }

        using var page = new Bitmap(w + pad * 2, h + pad * 2, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(page))
            g.Clear(Color.White);
        var src = scaled.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var dst = page.LockBits(new Rectangle(0, 0, page.Width, page.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var s = new byte[src.Stride * h];
            var d = new byte[dst.Stride * page.Height];
            System.Runtime.InteropServices.Marshal.Copy(src.Scan0, s, 0, s.Length);
            System.Runtime.InteropServices.Marshal.Copy(dst.Scan0, d, 0, d.Length);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * src.Stride + x * 4;
                int lum = (s[i + 2] * 299 + s[i + 1] * 587 + s[i] * 114) / 1000;
                if (lum < threshold) continue;
                int j = (y + pad) * dst.Stride + (x + pad) * 4;
                d[j] = d[j + 1] = d[j + 2] = 0;
            }
            System.Runtime.InteropServices.Marshal.Copy(d, 0, dst.Scan0, d.Length);
        }
        finally
        {
            scaled.UnlockBits(src);
            page.UnlockBits(dst);
        }

        using var bitmap = ToSoftwareBitmap(page);
        var result = await engine.RecognizeAsync(bitmap);
        return result.Text;
    }

    /// <summary>
    /// 裁下一塊（32 位元 ARGB）。比 <see cref="Bitmap.Clone(Rectangle, PixelFormat)"/> 快很多：
    /// Clone 在整張截圖上裁小塊時很慢，這裡只鎖定、複製那一塊的像素。
    /// </summary>
    public static Bitmap Crop(Bitmap source, Rectangle region)
    {
        var crop = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
        var src = source.LockBits(region, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var dst = crop.LockBits(new Rectangle(Point.Empty, crop.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[region.Width * 4];
                for (int y = 0; y < region.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(src.Scan0 + y * src.Stride, row, 0, row.Length);
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, dst.Scan0 + y * dst.Stride, row.Length);
                }
            }
            finally
            {
                crop.UnlockBits(dst);
            }
        }
        finally
        {
            source.UnlockBits(src);
        }
        return crop;
    }

    /// <summary>裁切後轉灰階，並把最暗～最亮拉滿到 0～255，讓淡色或彩色的小字更清楚。</summary>
    /// <param name="invertedBlue">
    /// 改用「255 − 藍色」當亮度：黃色底（藍≈0）變白、白字（藍≈255）變黑。
    /// 黃色經驗值條上的白字在一般灰階下和底色一樣亮，這樣才分得開。
    /// </param>
    private static Bitmap ToContrastGray(Bitmap source, Rectangle region, bool invertedBlue = false)
    {
        var crop = Crop(source, region);
        var data = crop.LockBits(new Rectangle(Point.Empty, crop.Size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var px = new byte[data.Stride * data.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            var lum = new byte[crop.Width * crop.Height];
            byte min = 255, max = 0;
            for (int y = 0; y < crop.Height; y++)
            for (int x = 0; x < crop.Width; x++)
            {
                int i = y * data.Stride + x * 4;
                byte l = invertedBlue ? (byte)(255 - px[i]) : (byte)((px[i + 2] * 299 + px[i + 1] * 587 + px[i] * 114) / 1000);
                lum[y * crop.Width + x] = l;
                if (l < min) min = l;
                if (l > max) max = l;
            }
            int range = Math.Max(1, max - min);
            for (int y = 0; y < crop.Height; y++)
            for (int x = 0; x < crop.Width; x++)
            {
                int i = y * data.Stride + x * 4;
                byte v = (byte)((lum[y * crop.Width + x] - min) * 255 / range);
                px[i] = px[i + 1] = px[i + 2] = v;
                px[i + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
        }
        finally
        {
            crop.UnlockBits(data);
        }
        return crop;
    }

    /// <summary>辨識整張圖，回傳每一行的文字（已去除空白）與在原圖中的位置。scale 為辨識前的放大倍率。</summary>
    public static async Task<IReadOnlyList<OcrLine>> ReadLinesAsync(Bitmap source, double scale)
    {
        var engine = Engine ?? throw new InvalidOperationException("這台電腦沒有可用的 OCR 辨識語言（設定 → 時間與語言 → 語言，新增繁體中文或英文）。");
        int max = (int)OcrEngine.MaxImageDimension;
        scale = Math.Min(scale, Math.Min((double)max / source.Width, (double)max / source.Height));

        using var scaled = new Bitmap((int)(source.Width * scale), (int)(source.Height * scale), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(Point.Empty, scaled.Size));
        }
        using var bitmap = ToSoftwareBitmap(scaled);
        var result = await engine.RecognizeAsync(bitmap);

        var lines = new List<OcrLine>();
        foreach (var line in result.Lines)
        {
            if (line.Words.Count == 0) continue;
            double l = line.Words.Min(w => w.BoundingRect.X), t = line.Words.Min(w => w.BoundingRect.Y);
            double r = line.Words.Max(w => w.BoundingRect.X + w.BoundingRect.Width), b = line.Words.Max(w => w.BoundingRect.Y + w.BoundingRect.Height);
            lines.Add(new OcrLine(Normalize(line.Text),
                new RectangleF((float)(l / scale), (float)(t / scale), (float)((r - l) / scale), (float)((b - t) / scale))));
        }
        return lines;
    }

    /// <summary>
    /// 把像素直接複製成 OCR 用的 SoftwareBitmap（BGRA）。
    /// 以前是先存成 PNG 再解碼，每次辨識都多做一次壓縮與解壓，現在省掉這段。
    /// </summary>
    private static SoftwareBitmap ToSoftwareBitmap(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height, row = w * 4;
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new byte[row * h];
            for (int y = 0; y < h; y++)
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * row, row);
            return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    /// <summary>
    /// 從辨識文字取出第一個數值。支援「1075(861+214)」這種格式，並檢查括號內相加是否等於總值，
    /// 對不上視為辨識錯誤回傳 null。
    /// </summary>
    public static int? ParseStat(string text)
    {
        var t = Normalize(text);
        var m = Regex.Match(t, @"(\d{1,6})(?:\((\d{1,6})\+(\d{1,6})\))?");
        if (!m.Success)
            return null;
        int total = int.Parse(m.Groups[1].Value);
        if (m.Groups[2].Success && int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[3].Value) != total)
            return null;
        return total;
    }

    /// <summary>取出「總值(基礎+加成)」格式的總值，且基礎＋加成必須等於總值；格式不符回傳 null。</summary>
    public static int? ParseStatWithBreakdown(string text)
    {
        var m = Regex.Match(Normalize(text), @"(\d{1,6})\((\d{1,6})\+(\d{1,6})\)");
        if (!m.Success) return null;
        int total = int.Parse(m.Groups[1].Value);
        return int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[3].Value) == total ? total : null;
    }

    /// <summary>去掉空白、全形轉半形，並修正 OCR 常見的字母／數字混淆。</summary>
    public static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            char c = ch is >= '０' and <= '９' ? (char)(ch - '０' + '0') : ch;
            c = c switch
            {
                '（' => '(',
                '）' => ')',
                '＋' => '+',
                '／' => '/',
                '％' => '%',
                'O' or 'o' => '0',
                'l' or 'I' or '|' => '1',
                _ => c,
            };
            if (!char.IsWhiteSpace(c))
                sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>OCR 辨識出的一行文字（已去除空白）與其在原圖中的位置。</summary>
public sealed record OcrLine(string Text, RectangleF Bounds);

/// <summary>逐格辨識時的影像處理方式。</summary>
public enum CellVariant
{
    /// <summary>放大到字高約 96 像素（預設，正常大小的字最準）。</summary>
    Smooth,
    /// <summary>放得更大，適合很小的字。</summary>
    Large,
    /// <summary>先轉灰階並拉高對比再放大，適合淡色或彩色的小字。</summary>
    Contrast,
    /// <summary>以「255 − 藍色」轉灰階並拉高對比，適合黃色底上的白字（經驗值條）。</summary>
    InvertedBlue,
}
