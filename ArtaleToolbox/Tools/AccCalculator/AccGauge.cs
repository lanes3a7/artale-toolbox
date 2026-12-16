using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.AccCalculator;

/// <summary>大字命中率 + 血條式進度條。100% 綠色、50% 以上橘色、未滿 50% 紅色。</summary>
public sealed class AccGauge : Control
{
    private double? _rate;
    private readonly FontFamily _family = Gfx.PickFamily("Segoe UI Black", "Arial Black", "Arial");

    public AccGauge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    /// <summary>0–100；null 表示尚無資料。</summary>
    public double? Rate
    {
        get => _rate;
        set
        {
            if (_rate == value) return;
            _rate = value;
            Invalidate();
        }
    }

    public static string Format(double rate) => rate >= 100 ? "100%" : $"{Math.Floor(rate * 10) / 10:0.0}%";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float s = DeviceDpi / 96f;

        var (top, bottom, outline) = _rate switch
        {
            null => (Color.White, Color.FromArgb(230, 220, 200), Gfx.Ink),
            >= 100 => (Color.FromArgb(200, 255, 170), Color.FromArgb(70, 185, 60), Color.FromArgb(25, 80, 20)),
            >= 50 => (Color.FromArgb(255, 228, 92), Color.FromArgb(255, 150, 26), Gfx.Ink),
            _ => (Color.FromArgb(255, 140, 120), Color.FromArgb(224, 48, 30), Color.FromArgb(110, 14, 10)),
        };

        float barH = 14 * s;
        var textArea = new RectangleF(0, 0, Width, Height - barH - 8 * s);
        Gfx.OutlinedText(g, _rate is double r ? Format(r) : "—", _family, FontStyle.Regular, 40 * s, textArea,
            top, outline, 6 * s, shadow: true, fillBottom: bottom);

        var bar = new RectangleF(4 * s, Height - barH - 2 * s, Width - 8 * s, barH);
        using (var path = Gfx.RoundRect(bar, barH / 2))
        using (var track = new SolidBrush(Color.FromArgb(74, 46, 24)))
            g.FillPath(track, path);
        float w = (bar.Width - 4 * s) * (float)((_rate ?? 0) / 100.0);
        if (w > 1)
        {
            var fill = new RectangleF(bar.X + 2 * s, bar.Y + 2 * s, Math.Max(w, 10 * s), bar.Height - 4 * s);
            using var path = Gfx.RoundRect(fill, fill.Height / 2);
            using var brush = new LinearGradientBrush(fill, top, bottom, 90f);
            g.FillPath(brush, path);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _family.Dispose();
        base.Dispose(disposing);
    }
}
