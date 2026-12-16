using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.AccCalculator;

public sealed class AccCalculatorTool : ITool
{
    public string Name => "命中率計算機";
    public string Description => "選擇怪物、輸入角色數值，算出實際命中率與 100% 命中需求。";

    public Form CreateWindow() => new AccCalculatorForm();

    /// <summary>白色準心圖示。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var outer = RectangleF.Inflate(b, -2, -2);
        g.DrawEllipse(pen, outer);
        var inner = RectangleF.Inflate(b, -b.Width * 0.3f, -b.Height * 0.3f);
        using var fill = new SolidBrush(Color.White);
        g.FillEllipse(fill, RectangleF.Inflate(inner, -inner.Width * 0.2f, -inner.Height * 0.2f));
        float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2;
        g.DrawLine(pen, cx, b.Y - 3, cx, b.Y + 6);
        g.DrawLine(pen, cx, b.Bottom - 6, cx, b.Bottom + 3);
        g.DrawLine(pen, b.X - 3, cy, b.X + 6, cy);
        g.DrawLine(pen, b.Right - 6, cy, b.Right + 3, cy);
    }
}
