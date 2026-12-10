using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace GameToolbox.Common;

/// <summary>「一般」風格的木紋標題列：描邊大標題 + 副標題。高度建議 88（100% 縮放）。</summary>
public sealed class WoodHeader : Control
{
    private readonly string _title;
    private readonly string _subtitle;
    private readonly Font _subFont = new("Microsoft JhengHei UI", 9.5f);
    private readonly FontFamily _titleFamily = new("Microsoft JhengHei UI");

    public WoodHeader(string title, string subtitle)
    {
        _title = title;
        _subtitle = subtitle;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float scale = DeviceDpi / 96f;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var rect = new Rectangle(0, 0, Width, Height);
        using (var wood = new LinearGradientBrush(rect, Color.FromArgb(128, 82, 44), Gfx.WoodDark, 90f))
            g.FillRectangle(wood, rect);
        using (var gold = new Pen(Gfx.Gold, 3f * scale))
            g.DrawLine(gold, 0, Height - 2 * scale, Width, Height - 2 * scale);

        g.ScaleTransform(scale, scale);
        Gfx.OutlinedText(g, _title, _titleFamily, FontStyle.Bold, 28f,
            new RectangleF(0, 12, Width / scale, 40), Color.White, Gfx.Ink, 5f,
            shadow: true, fillBottom: Color.FromArgb(255, 226, 150));
        g.ResetTransform();

        var sub = new Rectangle(0, (int)(56 * scale), Width, (int)(22 * scale));
        TextRenderer.DrawText(g, _subtitle, _subFont, sub, Color.FromArgb(255, 232, 190),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _subFont.Dispose();
            _titleFamily.Dispose();
        }
        base.Dispose(disposing);
    }
}
