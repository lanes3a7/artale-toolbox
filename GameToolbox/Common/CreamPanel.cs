using System.Drawing.Drawing2D;

namespace GameToolbox.Common;

/// <summary>「一般」風格的米色圓角面板（金色外框）。放在暖色背景上使用。</summary>
public class CreamPanel : Panel
{
    public bool Highlight { get; set; }

    public CreamPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(250, 238, 210);
        Padding = new Padding(12);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        var r = new RectangleF(1.5f * s, 1.5f * s, Width - 3f * s, Height - 3f * s);
        using var path = Gfx.RoundRect(r, 10 * s);
        using var fill = new LinearGradientBrush(r, Gfx.CreamTop, Highlight ? Color.FromArgb(255, 226, 170) : Gfx.CreamBottom, 90f);
        using var border = new Pen(Highlight ? Gfx.OrangeBottom : Gfx.Gold, (Highlight ? 2.5f : 2f) * s);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
    }
}
