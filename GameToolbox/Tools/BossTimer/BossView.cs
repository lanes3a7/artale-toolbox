using System.Drawing.Drawing2D;
using System.Drawing.Text;

using GameToolbox.Common;
using GameToolbox.Tools.RespawnTimer;

namespace GameToolbox.Tools.BossTimer;

public enum BossRowState
{
    /// <summary>還沒按過重置鍵。</summary>
    Idle,
    Running,
    /// <summary>剩下的秒數小於「轉紅」設定。</summary>
    Warning,
    /// <summary>冷卻結束，BOSS 隨時會放這個技能。</summary>
    Due,
}

/// <summary>浮窗上的一列倒數器。</summary>
public sealed record BossRow(string Name, string Hint, string Time, double Fraction, BossRowState State);

/// <summary>
/// BOSS 技能冷卻計時浮窗的畫面：每個啟用中的倒數器一列，列數決定視窗高度（見 <see cref="SizeFor"/>）。
/// 外觀沿用重生計時器的「一般」「極簡」兩種主題。
/// </summary>
public sealed class BossView : Control
{
    // 100% 縮放下的版面（邏輯像素）
    private const int AdvWidth = 230, AdvTop = 34, AdvRow = 46, AdvBottom = 10;
    private const int MinWidth = 210, MinTop = 28, MinRow = 40, MinBottom = 6;

    private Theme _theme = Theme.Normal;
    private IReadOnlyList<BossRow> _rows = Array.Empty<BossRow>();

    private readonly FontFamily _digitFamily = Gfx.PickFamily("Segoe UI Black", "Arial Black", "Arial");
    private readonly Font _titleFont = new("Microsoft JhengHei UI", 8.5f, FontStyle.Bold);
    private readonly Font _nameFont = new("Microsoft JhengHei UI", 10, FontStyle.Bold);
    private readonly Font _hintFont = new("Microsoft JhengHei UI", 8);
    private readonly Font _minimalTimeFont = new("Consolas", 17, FontStyle.Bold);

    public BossView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>浮窗大小（邏輯像素），沒有啟用任何倒數器時仍留一列放提示。</summary>
    public static Size SizeFor(Theme theme, int rows)
    {
        rows = Math.Max(1, rows);
        return theme.Style == ThemeStyle.Adventure
            ? new Size(AdvWidth, AdvTop + rows * AdvRow + AdvBottom)
            : new Size(MinWidth, MinTop + rows * MinRow + MinBottom);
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
    public void Display(IReadOnlyList<BossRow> rows)
    {
        if (rows.Count == _rows.Count && rows.Zip(_rows).All(p => Same(p.First, p.Second)))
            return;
        _rows = rows;
        Invalidate();
    }

    private bool Same(BossRow a, BossRow b) =>
        a with { Fraction = 0 } == b with { Fraction = 0 } &&
        (_theme.Style != ThemeStyle.Adventure || Math.Abs(a.Fraction - b.Fraction) < 0.002);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        if (_theme.Style == ThemeStyle.Adventure)
            PaintAdventure(g);
        else
            PaintMinimal(g);
    }

    private static Color TimeColor(BossRowState s, Color normal) => s switch
    {
        BossRowState.Warning or BossRowState.Due => Color.FromArgb(214, 36, 24),
        BossRowState.Idle => Color.FromArgb(150, 130, 110),
        _ => normal,
    };

    // ───────────── 一般（奇幻冒險風） ─────────────

    private void PaintAdventure(Graphics g)
    {
        float scale = Width / (float)AdvWidth;
        g.Clear(Gfx.WoodDark);
        g.ScaleTransform(scale, scale);
        float h = Height / scale;

        var panel = new RectangleF(4, 4, AdvWidth - 8, h - 8);
        using (var path = Gfx.RoundRect(panel, 10))
        using (var fill = new LinearGradientBrush(panel, Gfx.CreamTop, Gfx.CreamBottom, 90f))
        using (var border = new Pen(Gfx.Gold, 2.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        var tab = new RectangleF((AdvWidth - 96) / 2f, 9, 96, 20);
        using (var path = Gfx.RoundRect(tab, 10))
        using (var fill = new LinearGradientBrush(tab, Gfx.OrangeTop, Gfx.OrangeBottom, 90f))
        using (var border = new Pen(Color.FromArgb(160, 80, 24), 1.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        Gfx.OutlinedText(g, "技能冷卻", _titleFont.FontFamily, FontStyle.Bold, 12f, tab,
            Color.White, Color.FromArgb(150, 70, 20), 3f);

        if (_rows.Count == 0)
        {
            DrawText(g, "右鍵 →「設定…」啟用倒數器", _hintFont, new RectangleF(10, AdvTop, AdvWidth - 20, AdvRow), Gfx.Brown,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, scale);
            return;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            float y = AdvTop + i * AdvRow;
            if (i > 0)
            {
                using var sep = new Pen(Color.FromArgb(70, Gfx.Brown), 1f);
                g.DrawLine(sep, 16, y - 3, AdvWidth - 16, y - 3);
            }

            DrawText(g, row.Name, _nameFont, new RectangleF(14, y, 118, 18), Gfx.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, scale);
            DrawText(g, row.Hint, _hintFont, new RectangleF(14, y + 17, 118, 14),
                row.State == BossRowState.Due ? Color.FromArgb(214, 36, 24) : Gfx.Brown,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, scale);

            var (top, bottom, outline) = row.State switch
            {
                BossRowState.Warning or BossRowState.Due =>
                    (Color.FromArgb(255, 130, 100), Color.FromArgb(226, 40, 28), Color.FromArgb(110, 14, 10)),
                BossRowState.Idle => (Color.FromArgb(235, 225, 210), Color.FromArgb(205, 190, 170), Color.FromArgb(130, 105, 80)),
                _ => (Color.White, Color.FromArgb(255, 232, 170), Gfx.Ink),
            };
            Gfx.OutlinedText(g, row.Time, _digitFamily, FontStyle.Regular, 22f, new RectangleF(130, y, 88, 31),
                top, outline, 4f, fillBottom: bottom);

            // 進度條：剩下的時間
            var bar = new RectangleF(14, y + 33, AdvWidth - 28, 8);
            using (var path = Gfx.RoundRect(bar, 4))
            using (var track = new SolidBrush(Color.FromArgb(74, 46, 24)))
                g.FillPath(track, path);
            float fraction = row.State == BossRowState.Due ? 1f : (float)row.Fraction;
            float w = (bar.Width - 2) * fraction;
            if (w > 1f)
            {
                var fillRect = new RectangleF(bar.X + 1, bar.Y + 1, Math.Max(w, 6f), bar.Height - 2);
                var (c1, c2) = row.State is BossRowState.Warning or BossRowState.Due
                    ? (Color.FromArgb(255, 140, 120), Color.FromArgb(224, 48, 30))
                    : (Color.FromArgb(255, 228, 92), Color.FromArgb(255, 150, 26));
                using var path = Gfx.RoundRect(fillRect, 3);
                using var brush = new LinearGradientBrush(fillRect, c1, c2, 90f);
                g.FillPath(brush, path);
            }
        }
    }

    // ───────────── 極簡 ─────────────

    private void PaintMinimal(Graphics g)
    {
        float scale = Width / (float)MinWidth;
        g.Clear(Color.White);
        DrawText(g, "BOSS 技能冷卻", _hintFont, new RectangleF(0, 4, MinWidth, 20), Color.DimGray,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, scale);

        if (_rows.Count == 0)
        {
            DrawText(g, "右鍵 →「設定…」啟用倒數器", _hintFont, new RectangleF(6, MinTop, MinWidth - 12, MinRow), Color.DimGray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, scale);
            return;
        }

        using var sep = new Pen(Color.Gainsboro, 1f);
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            float y = MinTop + i * MinRow;
            g.DrawLine(sep, 8 * scale, (y - 1) * scale, (MinWidth - 8) * scale, (y - 1) * scale);
            DrawText(g, row.Name, _nameFont, new RectangleF(8, y + 1, 110, 18), Color.Black,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, scale);
            DrawText(g, row.Hint, _hintFont, new RectangleF(8, y + 20, 110, 14),
                row.State == BossRowState.Due ? Color.Red : Color.DimGray,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, scale);
            DrawText(g, row.Time, _minimalTimeFont, new RectangleF(112, y, MinWidth - 118, MinRow), TimeColor(row.State, Color.Black),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter, scale);
        }
    }

    /// <summary>以邏輯座標指定位置的文字（字型本身已隨 DPI 放大，位置要乘上縮放）。</summary>
    private static void DrawText(Graphics g, string text, Font font, RectangleF logical, Color color, TextFormatFlags flags, float scale)
    {
        var state = g.Save();
        g.ResetTransform();
        var r = Rectangle.Round(new RectangleF(logical.X * scale, logical.Y * scale, logical.Width * scale, logical.Height * scale));
        TextRenderer.DrawText(g, text, font, r, color, flags | TextFormatFlags.NoPadding);
        g.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _digitFamily.Dispose();
            _titleFont.Dispose();
            _nameFont.Dispose();
            _hintFont.Dispose();
            _minimalTimeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
