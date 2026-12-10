using System.Drawing.Drawing2D;
using GameToolbox.Common;

namespace GameToolbox.Platform;

public enum BackButtonLook
{
    /// <summary>放在木紋標題列上：半透明白底膠囊 +「‹ 工具目錄」。</summary>
    OnWood,
    /// <summary>放在「一般」風格面板上：橘色小圓鈕。</summary>
    Adventure,
    /// <summary>放在極簡白底上：淺灰小圓鈕。</summary>
    Minimal,
}

/// <summary>每個工具都放一顆：按下關閉工具視窗，平台會自動回到工具目錄。</summary>
public sealed class BackToMenuButton : Control
{
    public const string Caption = "工具目錄";
    private static readonly ToolTip Tip = new();

    private BackButtonLook _look;
    private bool _hover;
    private bool _pressed;
    private readonly Font _font = new("Microsoft JhengHei UI", 9, FontStyle.Bold);

    public BackToMenuButton(BackButtonLook look)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        AccessibleName = "回到工具目錄";
        AccessibleRole = AccessibleRole.PushButton;
        Look = look;
        Tip.SetToolTip(this, "回到工具目錄");
    }

    public BackButtonLook Look
    {
        get => _look;
        set
        {
            _look = value;
            TabStop = value == BackButtonLook.OnWood;
            Invalidate();
        }
    }

    /// <summary>100% 縮放下的建議尺寸。尺寸由放置的視窗設定（自動縮放的視窗直接用，否則自行換算 DPI）。</summary>
    public static Size LogicalSizeFor(BackButtonLook look) => look == BackButtonLook.OnWood ? new Size(96, 28) : new Size(22, 22);

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        FindForm()?.Close();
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

        Color fill, border, glyph;
        switch (_look)
        {
            case BackButtonLook.OnWood:
                fill = Color.FromArgb(new[] { 40, 80, 110 }[strength], Color.White);
                border = Color.FromArgb(150, 255, 230, 180);
                glyph = Color.White;
                break;
            case BackButtonLook.Adventure:
                fill = new[] { Gfx.OrangeTop, Color.FromArgb(255, 170, 60), Gfx.OrangeBottom }[strength];
                border = Color.FromArgb(160, 80, 24);
                glyph = Color.White;
                break;
            default:
                fill = new[] { Color.FromArgb(238, 238, 238), Color.FromArgb(215, 215, 215), Color.FromArgb(190, 190, 190) }[strength];
                border = Color.FromArgb(200, 200, 200);
                glyph = Color.FromArgb(90, 90, 90);
                break;
        }

        using (var path = _look == BackButtonLook.OnWood ? Gfx.RoundRect(r, r.Height / 2) : Ellipse(r))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(border, 1f * s))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        // 左箭頭
        float h = (_look == BackButtonLook.OnWood ? 9f : 8f) * s;
        float cx = _look == BackButtonLook.OnWood ? 16f * s : Width / 2f - 1f * s;
        float cy = Height / 2f;
        using (var pen = new Pen(glyph, 2.2f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(pen, new[] { new PointF(cx + h / 2.4f, cy - h / 2), new PointF(cx - h / 4, cy), new PointF(cx + h / 2.4f, cy + h / 2) });

        if (_look == BackButtonLook.OnWood)
        {
            var textRect = new Rectangle((int)(26 * s), 0, Width - (int)(30 * s), Height);
            TextRenderer.DrawText(g, Caption, _font, textRect, glyph, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    private static GraphicsPath Ellipse(RectangleF r)
    {
        var p = new GraphicsPath();
        p.AddEllipse(r);
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Tip.SetToolTip(this, null);
            _font.Dispose();
        }
        base.Dispose(disposing);
    }
}
