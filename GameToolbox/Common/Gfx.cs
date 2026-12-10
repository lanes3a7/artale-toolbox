using System.Drawing.Drawing2D;

namespace GameToolbox.Common;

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
