using System.Drawing.Drawing2D;
using ArtaleToolbox.Common;

namespace ArtaleToolbox.Platform;

/// <summary>放在木紋標題列上的文字小按鈕（半透明白底膠囊），外觀與「‹ 工具目錄」一致。</summary>
public sealed class WoodPillButton : Control
{
    private bool _hover, _pressed;
    private readonly Font _font = new("Microsoft JhengHei UI", 9, FontStyle.Bold);

    public WoodPillButton(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Text = text;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = text;
        AccessibleRole = AccessibleRole.PushButton;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        int strength = _pressed ? 2 : _hover || (Focused && ShowFocusCues) ? 1 : 0;
        using (var path = Gfx.RoundRect(r, r.Height / 2))
        using (var brush = new SolidBrush(Color.FromArgb(new[] { 40, 80, 110 }[strength], Color.White)))
        using (var pen = new Pen(Color.FromArgb(150, 255, 230, 180), 1f * s))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
        Gfx.Text(g, Text, _font, new Rectangle(0, 0, Width, Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _font.Dispose();
        base.Dispose(disposing);
    }
}
