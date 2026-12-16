using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ArtaleToolbox.Common;

namespace ArtaleToolbox.Platform;

/// <summary>工具目錄中的一張卡片。Tool 為 null 時顯示「即將推出」的佔位卡。</summary>
public sealed class ToolCard : Control
{
    public static readonly Size LogicalSize = new(220, 128);

    private readonly ITool? _tool;
    private readonly Font _nameFont = new("Microsoft JhengHei UI", 12, FontStyle.Bold);
    private readonly Font _nameFontSmall = new("Microsoft JhengHei UI", 10.5f, FontStyle.Bold); // 名稱太長時改用
    private readonly Font _descFont = new("Microsoft JhengHei UI", 9);
    private bool _hover;
    private bool _pressed;

    public ToolCard(ITool? tool)
    {
        _tool = tool;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = tool is null ? Cursors.Default : Cursors.Hand;
        TabStop = tool is not null;
        AccessibleName = tool?.Name ?? "更多工具即將推出";
        AccessibleRole = AccessibleRole.PushButton;
    }

    public ITool? Tool => _tool;

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_tool is not null && e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float scale = Width / (float)LogicalSize.Width;
        Gfx.HighQuality(g);
        g.ScaleTransform(scale, scale);

        bool active = _tool is not null && (_hover || (Focused && ShowFocusCues));
        float lift = active && !_pressed ? -2f : 0f;
        var card = new RectangleF(4, 6 + lift, LogicalSize.Width - 8, LogicalSize.Height - 12);

        if (_tool is null)
        {
            PaintPlaceholder(g, card);
            return;
        }

        // 陰影
        using (var shadowPath = Gfx.RoundRect(new RectangleF(card.X + 1, card.Y + 4 - lift, card.Width, card.Height), 12))
        using (var shadow = new SolidBrush(Color.FromArgb(active ? 60 : 35, 60, 30, 0)))
            g.FillPath(shadow, shadowPath);

        using (var path = Gfx.RoundRect(card, 12))
        using (var fill = new LinearGradientBrush(card, Gfx.CreamTop, Gfx.CreamBottom, 90f))
        using (var border = new Pen(active ? Gfx.OrangeBottom : Gfx.Gold, active ? 3f : 2f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        // 圓形徽章 + 工具圖示
        var badge = new RectangleF(card.X + 16, card.Y + 18, 52, 52);
        using (var fill = new LinearGradientBrush(badge, Gfx.OrangeTop, Gfx.OrangeBottom, 90f))
        using (var ring = new Pen(Color.FromArgb(160, 80, 24), 2f))
        {
            g.FillEllipse(fill, badge);
            g.DrawEllipse(ring, badge);
        }
        _tool.DrawIcon(g, RectangleF.Inflate(badge, -12, -12));

        // 文字（Gfx.Text 和 TextRenderer 一樣不吃縮放，改換算成實際像素）
        g.ResetTransform();
        var nameRect = ToDevice(new RectangleF(card.X + 80, card.Y + 16, card.Width - 90, 28), scale);
        var descRect = ToDevice(new RectangleF(card.X + 80, card.Y + 44, card.Width - 90, card.Height - 52), scale);
        var nameFont = TextRenderer.MeasureText(g, _tool.Name, _nameFont, Size.Empty, TextFormatFlags.NoPadding).Width > nameRect.Width
            ? _nameFontSmall : _nameFont;
        Gfx.Text(g, _tool.Name, nameFont, nameRect, Gfx.Ink,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        Gfx.Text(g, _tool.Description, _descFont, descRect, Gfx.Brown,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
    }

    private void PaintPlaceholder(Graphics g, RectangleF card)
    {
        float scale = Width / (float)LogicalSize.Width;
        using (var path = Gfx.RoundRect(card, 12))
        using (var fill = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
        using (var border = new Pen(Color.FromArgb(200, 175, 130), 2f) { DashStyle = DashStyle.Dash })
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        var plus = new RectangleF(card.X + card.Width / 2 - 14, card.Y + 22, 28, 28);
        using (var pen = new Pen(Color.FromArgb(200, 175, 130), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawLine(pen, plus.Left, plus.Top + plus.Height / 2, plus.Right, plus.Top + plus.Height / 2);
            g.DrawLine(pen, plus.Left + plus.Width / 2, plus.Top, plus.Left + plus.Width / 2, plus.Bottom);
        }
        g.ResetTransform();
        var textRect = ToDevice(new RectangleF(card.X, card.Y + 58, card.Width, 30), scale);
        Gfx.Text(g, "更多工具即將推出", _descFont, textRect, Color.FromArgb(160, 130, 90),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static Rectangle ToDevice(RectangleF r, float scale) =>
        Rectangle.Round(new RectangleF(r.X * scale, r.Y * scale, r.Width * scale, r.Height * scale));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _nameFont.Dispose();
            _nameFontSmall.Dispose();
            _descFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
