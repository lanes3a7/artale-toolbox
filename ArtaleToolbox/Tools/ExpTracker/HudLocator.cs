using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ArtaleToolbox.Tools.ExpTracker;

/// <summary>找到的 EXP 條：位置與水平、垂直各自的縮放倍率（相對於 1 倍大小的狀態列）。</summary>
internal readonly record struct HudBars(int ExpLeft, int ExpTop, float ScaleX, float ScaleY);

/// <summary>
/// 直接在畫面上找 HP、MP、EXP 三條狀態條，不靠「狀態列貼齊左下角、等比縮放」的版面假設。
/// <para>
/// 三條等寬、並排在同一列，上下各有白色外框線。1 倍大小時每條寬 225、外框上緣到下緣 28 像素，
/// 第二條起點距第一條 1.035 條寬、第三條距第二條 1.124 條寬（實測 1919×1009、959×999、1919×485 三種視窗都一樣）。
/// 在畫面下半部逐列找「三段等長的亮線、間距符合這個比例」，第三段就是 EXP 條；
/// 條寬除以 225 得到水平倍率、上下外框距離除以 28 得到垂直倍率，所以視窗被非等比拉伸時也算得準。
/// </para>
/// </summary>
internal static class HudLocator
{
    private const float RefBarWidth = 225, RefBarHeight = 28;
    private const float Gap1 = 1.035f, Gap2 = 1.124f; // 第二、三條起點的間距 ÷ 條寬

    public static HudBars? Find(Bitmap shot)
    {
        int w = shot.Width, h = shot.Height;
        int y0 = h * 55 / 100; // 狀態列在畫面下方
        if (w < 100 || h - y0 < 10)
            return null;

        var lum = Luminance(shot, new Rectangle(0, y0, w, h - y0));
        int rows = h - y0;

        // 逐列找三段等長亮線；記下每個符合的列與 EXP 條的左端、長度
        var hits = new List<(int Y, int Left, int Len)>();
        var runs = new List<(int Start, int Len)>();
        for (int r = 0; r < rows; r++)
        {
            runs.Clear();
            int rowStart = r * w;
            for (int x = 0; x < w;)
            {
                if (lum[rowStart + x] < BrightLevel) { x++; continue; }
                int s = x;
                while (x < w && lum[rowStart + x] >= BrightLevel) x++;
                if (x - s >= MinBarWidth) runs.Add((s, x - s));
            }
            if (MatchTriple(runs) is { } exp)
                hits.Add((y0 + r, exp.Start, exp.Len));
        }
        if (hits.Count == 0)
            return null;

        // 取最寬的一組（右下角的小圖示偶爾也排成三個等寬；狀態條遠比它們寬），上下外框是它最上與最下的列
        var bar = hits.GroupBy(hh => (Left: hh.Left / 3, Len: hh.Len / 3))
                      .OrderByDescending(g => g.Average(hh => hh.Len)).ThenByDescending(g => g.Count()).First().ToList();
        int left = (int)Math.Round(bar.Average(b => b.Left));
        float width = (float)bar.Average(b => b.Len);
        int top = bar.Min(b => b.Y), bottom = bar.Max(b => b.Y);

        float sx = width / RefBarWidth;
        // 依視窗大小估的倍率（狀態列等比縮放：min(高 ÷ 1009, 寬 ÷ 1789)）差太多，多半是找到別的東西
        float expected = Math.Min(h / 1009f, w / 1789f);
        if (sx < expected * 0.5f || sx > expected * 2f)
            return null;
        // 外框太細（縮很小、或只找到一條線）時高度量不準，當作等比例
        float sy = bottom - top >= 6 ? (bottom - top) / RefBarHeight : sx;
        if (Math.Abs(sy / sx - 1) < 0.12f)
            sy = sx;
        return new HudBars(left, top, sx, sy);
    }

    private const int BrightLevel = 140; // 外框白線（縮小、模糊後也有 150 以上）；背景約 50
    private const int MinBarWidth = 25;  // 條寬 225 × 0.11 倍以上才找

    /// <summary>找三段長度相近（±7%）、間距符合 HP／MP／EXP 比例的亮線，回傳第三段。</summary>
    private static (int Start, int Len)? MatchTriple(List<(int Start, int Len)> runs)
    {
        for (int i = 0; i + 2 < runs.Count; i++)
        {
            var a = runs[i];
            for (int j = i + 1; j + 1 < runs.Count; j++)
            {
                var b = runs[j];
                if (!Near(b.Len, a.Len, 0.07f) || !Near(b.Start - a.Start, a.Len * Gap1, 0.04f))
                    continue;
                for (int k = j + 1; k < runs.Count; k++)
                {
                    var c = runs[k];
                    if (Near(c.Len, a.Len, 0.07f) && Near(c.Start - b.Start, a.Len * Gap2, 0.04f))
                        return c;
                }
            }
            // 縮小、模糊後 HP 與 MP 之間的小縫會不見，兩條黏成一段：長度 = 1.035 條寬 + 條寬
            for (int k = i + 1; k < runs.Count; k++)
            {
                var c = runs[k];
                if (Near(a.Len, c.Len * (Gap1 + 1), 0.05f) && Near(c.Start - a.Start, c.Len * (Gap1 + Gap2), 0.04f))
                    return c;
            }
        }
        return null;
    }

    private static bool Near(float value, float target, float tolerance) => Math.Abs(value - target) <= target * tolerance + 1.5f;

    private static byte[] Luminance(Bitmap shot, Rectangle area)
    {
        var data = shot.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int w = area.Width, h = area.Height;
            var row = new byte[w * 4];
            var lum = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (int x = 0; x < w; x++)
                {
                    int i = x * 4;
                    lum[y * w + x] = (byte)((row[i + 2] * 77 + row[i + 1] * 150 + row[i] * 29) >> 8);
                }
            }
            return lum;
        }
        finally
        {
            shot.UnlockBits(data);
        }
    }
}
