using System.Drawing.Drawing2D;
using System.Drawing.Text;
using GameToolbox.Common;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>浮窗要顯示的內容。</summary>
/// <param name="Headline">大字：每小時經驗。</param>
/// <param name="SubHeadline">大字下方：每小時百分比。</param>
/// <param name="Rows">標籤與數值（已獲得、計時、預估升級）。</param>
/// <param name="Status">最下方狀態：目前等級／百分比、下次更新或錯誤。</param>
public sealed record TrackerDisplay(string Headline, string SubHeadline, IReadOnlyList<(string Label, string Value)> Rows, string Status, bool StatusIsError, bool Running);

public sealed record TrackerTheme(string Id, string Name, bool Adventure, Size Size, Color Background, bool RoundedCorners)
{
    public static readonly TrackerTheme Normal = new("normal", "一般", true, new Size(240, 196), Color.FromArgb(92, 58, 30), true);
    public static readonly TrackerTheme Minimal = new("minimal", "極簡", false, new Size(220, 160), Color.White, false);
    public static readonly IReadOnlyList<TrackerTheme> All = new[] { Normal, Minimal };
    public static TrackerTheme FromId(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Normal;
}

/// <summary>依主題自行繪製的經驗效率畫面；以主題的邏輯大小繪製，再依 DPI 等比縮放。</summary>
public sealed class TrackerView : Control
{
    private TrackerTheme _theme = TrackerTheme.Normal;
    private TrackerDisplay _display = new("--", "", Array.Empty<(string, string)>(), "", false, false);

    private readonly FontFamily _bigFamily = Gfx.PickFamily("Segoe UI Black", "Arial Black", "Arial");
    private readonly Font _minimalBig = new("Consolas", 22, FontStyle.Bold);
    private readonly Font _text = new("Microsoft JhengHei UI", 8.5f);
    private readonly Font _textBold = new("Microsoft JhengHei UI", 8.5f, FontStyle.Bold);
    private readonly Font _sub = new("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);

    public TrackerView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public TrackerTheme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            BackColor = value.Background;
            Invalidate();
        }
    }

    public void Display(TrackerDisplay display)
    {
        if (display.Headline == _display.Headline && display.SubHeadline == _display.SubHeadline && display.Status == _display.Status
            && display.StatusIsError == _display.StatusIsError && display.Running == _display.Running && display.Rows.SequenceEqual(_display.Rows))
            return;
        _display = display;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float scale = Width / (float)_theme.Size.Width;
        if (_theme.Adventure)
            PaintAdventure(g, scale);
        else
            PaintMinimal(g, scale);
    }

    private RectangleF Device(float x, float y, float w, float h, float scale) => new(x * scale, y * scale, w * scale, h * scale);

    private void PaintAdventure(Graphics g, float scale)
    {
        g.Clear(Gfx.WoodDark);
        g.ScaleTransform(scale, scale);
        float w = _theme.Size.Width, h = _theme.Size.Height;

        var panel = new RectangleF(4, 4, w - 8, h - 8);
        using (var path = Gfx.RoundRect(panel, 10))
        using (var fill = new LinearGradientBrush(panel, Gfx.CreamTop, Gfx.CreamBottom, 90f))
        using (var border = new Pen(Gfx.Gold, 2.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        var tab = new RectangleF(w / 2 - 43, 9, 86, 20);
        using (var path = Gfx.RoundRect(tab, 10))
        using (var fill = new LinearGradientBrush(tab, Gfx.OrangeTop, Gfx.OrangeBottom, 90f))
        using (var border = new Pen(Color.FromArgb(160, 80, 24), 1.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        Gfx.OutlinedText(g, "經驗效率", _textBold.FontFamily, FontStyle.Bold, 12f, tab,
            Color.White, Color.FromArgb(150, 70, 20), 3f, shadow: false);

        // 每小時經驗：未開始時用灰色
        var (top, bottom) = _display.Running ? (Color.White, Color.FromArgb(255, 232, 170)) : (Color.FromArgb(235, 228, 215), Color.FromArgb(205, 195, 178));
        Gfx.OutlinedText(g, _display.Headline, _bigFamily, FontStyle.Regular, 24f, new RectangleF(0, 32, w, 38),
            top, Gfx.Ink, 5f, shadow: true, fillBottom: bottom);

        g.ResetTransform();
        TextRenderer.DrawText(g, _display.SubHeadline, _sub, Rectangle.Round(Device(0, 70, w, 18, scale)), Color.FromArgb(200, 110, 20),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        float y = 92;
        foreach (var (label, value) in _display.Rows)
        {
            TextRenderer.DrawText(g, label, _text, Rectangle.Round(Device(16, y, 80, 17, scale)), Gfx.Brown,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, value, _textBold, Rectangle.Round(Device(80, y, w - 96, 17, scale)), Gfx.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            y += 18;
        }

        using (var pen = new Pen(Color.FromArgb(90, Gfx.Gold), 1f * scale))
            g.DrawLine(pen, 14 * scale, (h - 33) * scale, (w - 14) * scale, (h - 33) * scale);
        TextRenderer.DrawText(g, _display.Status, _text, Rectangle.Round(Device(10, h - 31, w - 20, 22, scale)),
            _display.StatusIsError ? Color.FromArgb(190, 70, 0) : Gfx.Brown,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void PaintMinimal(Graphics g, float scale)
    {
        g.Clear(Color.White);
        float w = _theme.Size.Width, h = _theme.Size.Height;
        TextRenderer.DrawText(g, _display.Headline, _minimalBig, Rectangle.Round(Device(0, 18, w, 36, scale)),
            _display.Running ? Color.Black : Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _display.SubHeadline, _sub, Rectangle.Round(Device(0, 54, w, 18, scale)), Color.DimGray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        float y = 76;
        foreach (var (label, value) in _display.Rows)
        {
            TextRenderer.DrawText(g, label, _text, Rectangle.Round(Device(12, y, 80, 17, scale)), Color.DimGray,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, value, _textBold, Rectangle.Round(Device(76, y, w - 88, 17, scale)), Color.Black,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            y += 17;
        }
        TextRenderer.DrawText(g, _display.Status, _text, Rectangle.Round(Device(6, h - 24, w - 12, 22, scale)),
            _display.StatusIsError ? Color.FromArgb(200, 60, 0) : Color.DimGray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bigFamily.Dispose();
            _minimalBig.Dispose();
            _text.Dispose();
            _textBold.Dispose();
            _sub.Dispose();
        }
        base.Dispose(disposing);
    }
}
