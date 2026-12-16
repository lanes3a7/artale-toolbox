using System.Drawing.Drawing2D;

namespace ArtaleToolbox.Common;

/// <summary>共用繪圖工具與「一般」風格配色。</summary>
public static class Gfx
{
    public static readonly Color WoodDark = Color.FromArgb(92, 58, 30);
    public static readonly Color Gold = Color.FromArgb(226, 168, 72);
    public static readonly Color Ink = Color.FromArgb(74, 42, 16);
    public static readonly Color Brown = Color.FromArgb(110, 69, 36);
    public static readonly Color CreamTop = Color.FromArgb(255, 249, 232);
    public static readonly Color CreamBottom = Color.FromArgb(241, 219, 170);
    public static readonly Color OrangeTop = Color.FromArgb(255, 190, 90);
    public static readonly Color OrangeBottom = Color.FromArgb(236, 120, 30);

    /// <summary>回傳第一個已安裝的字型家族；都沒有時用系統預設無襯線字型。</summary>
    public static FontFamily PickFamily(params string[] names)
    {
        using var installed = new System.Drawing.Text.InstalledFontCollection();
        foreach (var name in names)
        {
            var match = installed.Families.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return new FontFamily(match.Name);
        }
        return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif);
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// 浮窗上的一般文字。用法與 TextRenderer.DrawText 相同（位置為裝置像素，只套用目前的平移），
    /// 但用路徑繪製：TextRenderer 把筆畫對齊像素格，小號中文的細筆畫常斷掉或粗細不一；一般的灰階反鋸齒又偏淡。
    /// 這裡同一位置填兩次、（非粗體）再往右 0.3 像素填一次，邊緣的半透明像素變實，筆畫完整均勻又不會變成粗體。
    /// 支援的排版：Left／HorizontalCenter／Right、Top／VerticalCenter／Bottom、WordBreak、EndEllipsis。
    /// </summary>
    public static void Text(Graphics g, string text, Font font, RectangleF area, Color color, TextFormatFlags flags)
    {
        if (string.IsNullOrEmpty(text))
            return;
        using var format = new StringFormat(StringFormat.GenericDefault);
        format.Alignment = flags.HasFlag(TextFormatFlags.HorizontalCenter) ? StringAlignment.Center
            : flags.HasFlag(TextFormatFlags.Right) ? StringAlignment.Far : StringAlignment.Near;
        format.LineAlignment = flags.HasFlag(TextFormatFlags.VerticalCenter) ? StringAlignment.Center
            : flags.HasFlag(TextFormatFlags.Bottom) ? StringAlignment.Far : StringAlignment.Near;
        if (!flags.HasFlag(TextFormatFlags.WordBreak))
            format.FormatFlags |= StringFormatFlags.NoWrap;
        format.Trimming = flags.HasFlag(TextFormatFlags.EndEllipsis) ? StringTrimming.EllipsisCharacter : StringTrimming.None;

        var state = g.Save();
        try
        {
            // 和 TextRenderer 一樣只套用平移：字型大小已是裝置像素，不能再被縮放
            var m = g.Transform;
            area.Offset(m.OffsetX, m.OffsetY);
            m.Dispose();
            g.ResetTransform();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SetClip(area);

            float emPixels = font.SizeInPoints * g.DpiY / 72f;
            using var path = new GraphicsPath();
            path.AddString(text, font.FontFamily, (int)font.Style, emPixels, area, format);
            using var brush = new SolidBrush(color);
            g.FillPath(brush, path);
            g.FillPath(brush, path);
            if (!font.Bold) // 粗體本身夠粗，再偏移會太重
            {
                g.TranslateTransform(0.3f, 0);
                g.FillPath(brush, path);
            }
        }
        finally
        {
            g.Restore(state);
        }
    }

    /// <summary>浮窗繪圖的品質設定：反鋸齒、半像素校正（描邊字與圓角的邊緣較平滑、粗細一致）。</summary>
    public static void HighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
    }

    /// <summary>以路徑繪製置中的描邊文字（emSize 為邏輯像素）。</summary>
    public static void OutlinedText(Graphics g, string text, FontFamily family, FontStyle style, float emSize,
        RectangleF area, Color fill, Color outline, float outlineWidth, bool shadow = false, Color? fillBottom = null)
    {
        using var path = new GraphicsPath();
        path.AddString(text, family, (int)style, emSize, PointF.Empty, StringFormat.GenericTypographic);
        var b = path.GetBounds();
        using (var m = new Matrix())
        {
            m.Translate(area.X + (area.Width - b.Width) / 2 - b.X, area.Y + (area.Height - b.Height) / 2 - b.Y);
            path.Transform(m);
        }

        if (shadow)
        {
            using var sp = (GraphicsPath)path.Clone();
            using var m = new Matrix();
            m.Translate(2.5f, 3f);
            sp.Transform(m);
            using var shadowPen = new Pen(Color.FromArgb(70, 0, 0, 0), outlineWidth) { LineJoin = LineJoin.Round };
            g.DrawPath(shadowPen, sp);
        }

        using (var pen = new Pen(outline, outlineWidth) { LineJoin = LineJoin.Round })
            g.DrawPath(pen, path);

        var bounds = path.GetBounds();
        using Brush brush = fillBottom is Color bottom && bounds.Height > 0
            ? new LinearGradientBrush(RectangleF.Inflate(bounds, 0, 1), fill, bottom, 90f)
            : new SolidBrush(fill);
        g.FillPath(brush, path);
    }
}
