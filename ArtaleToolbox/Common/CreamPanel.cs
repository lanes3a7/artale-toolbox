using System.Drawing.Drawing2D;

namespace ArtaleToolbox.Common;

/// <summary>「一般」風格的米色圓角面板（金色外框）。放在暖色背景上使用。</summary>
public class CreamPanel : Panel
{
    public bool Highlight { get; set; }

    /// <summary>
    /// 面板內所有控制項先在背景畫好再一次顯示（WS_EX_COMPOSITED），避免內容變動時一個個重畫而閃爍。
    /// 只用在沒有清單、表格等可捲動控制項的面板：捲動時會整塊重畫，反而很卡。須在建立時設定。
    /// </summary>
    public bool Composited { get; init; }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            if (Composited)
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
            return cp;
        }
    }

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
