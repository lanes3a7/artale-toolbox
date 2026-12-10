using System.Drawing.Drawing2D;
using System.Drawing.Text;

using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>依 Theme 自行繪製的倒數畫面。</summary>
public sealed class TimerView : Control
{
    private Theme _theme = Theme.Minimal;
    private RespawnState _state;
    private string _digits = "--";
    private string _status = "";

    // 極簡版字型（與最初版本相同）
    private readonly Font _minimalDigitFont = new("Consolas", 48, FontStyle.Bold);
    private readonly Font _minimalStatusFont = new("Microsoft JhengHei UI", 9);

    // 一般版：數字用描邊路徑繪製，字型取第一個存在的粗黑字體
    private readonly FontFamily _adventureDigitFamily = PickFamily("Segoe UI Black", "Arial Black", "Arial");
    private readonly Font _adventureStatusFont = new("Microsoft JhengHei UI", 9, FontStyle.Bold);
    private readonly Font _adventureTitleFont = new("Microsoft JhengHei UI", 8.5f, FontStyle.Bold);

    public TimerView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public Theme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            BackColor = value.Background;
            Invalidate();
        }
    }

    /// <summary>更新顯示內容；內容沒變時不重繪。</summary>
    public void Display(RespawnState state, string digits, string status)
    {
        bool barChanged = _theme.Style == ThemeStyle.Adventure && Math.Abs(state.Fraction - _state.Fraction) > 0.001;
        if (!barChanged && state.IsWarning == _state.IsWarning && digits == _digits && status == _status)
            return;
        _state = state;
        _digits = digits;
        _status = status;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_theme.Style == ThemeStyle.Adventure)
            PaintAdventure(e.Graphics);
        else
            PaintMinimal(e.Graphics);
    }

    // ───────────── 極簡 ─────────────

    private void PaintMinimal(Graphics g)
    {
        g.Clear(Color.White);
        int statusH = LogicalToDeviceUnits(24);
        var digitRect = new Rectangle(0, 0, Width, Height - statusH);
        var statusRect = new Rectangle(0, Height - statusH, Width, statusH);
        TextRenderer.DrawText(g, _digits, _minimalDigitFont, digitRect, _state.IsWarning ? Color.Red : Color.Black,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _status, _minimalStatusFont, statusRect, Color.DimGray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    // ───────────── 一般（奇幻冒險風） ─────────────

    /// <summary>以 190×150 的邏輯座標繪製，再依 DPI 等比縮放。</summary>
    private void PaintAdventure(Graphics g)
    {
        float scale = Width / (float)_theme.Size.Width;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Gfx.WoodDark);
        g.ScaleTransform(scale, scale);

        // 面板：米色漸層 + 金色內框
        var panel = new RectangleF(4, 4, 182, 142);
        using (var path = Gfx.RoundRect(panel, 10))
        using (var fill = new LinearGradientBrush(panel, Gfx.CreamTop, Gfx.CreamBottom, 90f))
        using (var border = new Pen(Gfx.Gold, 2.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        using (var path = Gfx.RoundRect(RectangleF.Inflate(panel, -3, -3), 8))
        using (var shine = new Pen(Color.FromArgb(140, Color.White), 1f))
            g.DrawPath(shine, path);

        // 頂端橘色標籤
        var tab = new RectangleF(52, 9, 86, 20);
        using (var path = Gfx.RoundRect(tab, 10))
        using (var fill = new LinearGradientBrush(tab, Gfx.OrangeTop, Gfx.OrangeBottom, 90f))
        using (var border = new Pen(Color.FromArgb(160, 80, 24), 1.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        Gfx.OutlinedText(g, "重生倒數", _adventureTitleFont.FontFamily, FontStyle.Bold, 12f, tab,
            Color.White, Color.FromArgb(150, 70, 20), 3f, shadow: false);

        // 大數字：粗描邊 + 漸層填色 + 淡陰影
        var digitArea = new RectangleF(0, 30, 190, 66);
        var (top, bottom, outline) = _state.IsWarning
            ? (Color.FromArgb(255, 130, 100), Color.FromArgb(226, 40, 28), Color.FromArgb(110, 14, 10))
            : (Color.White, Color.FromArgb(255, 232, 170), Gfx.Ink);
        Gfx.OutlinedText(g, _digits, _adventureDigitFamily, FontStyle.Regular, 50f, digitArea,
            top, outline, 7f, shadow: true, fillBottom: bottom);

        // 血條式進度條
        var bar = new RectangleF(18, 100, 154, 14);
        using (var path = Gfx.RoundRect(bar, 7))
        using (var track = new SolidBrush(Color.FromArgb(74, 46, 24)))
            g.FillPath(track, path);
        float w = (bar.Width - 4) * (float)_state.Fraction;
        if (w > 1f)
        {
            var fillRect = new RectangleF(bar.X + 2, bar.Y + 2, Math.Max(w, 10f), bar.Height - 4);
            var (c1, c2) = _state.IsWarning
                ? (Color.FromArgb(255, 140, 120), Color.FromArgb(224, 48, 30))
                : (Color.FromArgb(255, 228, 92), Color.FromArgb(255, 150, 26));
            using var path = Gfx.RoundRect(fillRect, 5);
            using var brush = new LinearGradientBrush(fillRect, c1, c2, 90f);
            g.FillPath(brush, path);
            var hi = new RectangleF(fillRect.X + 3, fillRect.Y + 1, fillRect.Width - 6, fillRect.Height / 2 - 1);
            if (hi.Width > 2)
            {
                using var hiPath = Gfx.RoundRect(hi, 2);
                using var hiBrush = new SolidBrush(Color.FromArgb(90, Color.White));
                g.FillPath(hiBrush, hiPath);
            }
        }

        // 狀態文字
        g.ResetTransform();
        var statusRect = new Rectangle(0, (int)(118 * scale), Width, (int)(24 * scale));
        TextRenderer.DrawText(g, _status, _adventureStatusFont, statusRect, Gfx.Brown,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static FontFamily PickFamily(params string[] names)
    {
        using var installed = new InstalledFontCollection();
        foreach (var name in names)
        {
            var match = installed.Families.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return new FontFamily(match.Name);
        }
        return FontFamily.GenericSansSerif;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _minimalDigitFont.Dispose();
            _minimalStatusFont.Dispose();
            _adventureDigitFamily.Dispose();
            _adventureStatusFont.Dispose();
            _adventureTitleFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
