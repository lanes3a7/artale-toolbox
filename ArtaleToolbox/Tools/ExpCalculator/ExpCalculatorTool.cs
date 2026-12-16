using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.ExpCalculator;

public sealed class ExpCalculatorTool : ITool
{
    public string Name => "經驗值計算機";
    public string Description => "輸入等級與練功效率，算出升級還差多少經驗、要花多久。";

    public Form CreateWindow() => new ExpCalculatorForm();

    /// <summary>白色遞增長條 + 上升箭頭。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var fill = new SolidBrush(Color.White);
        float w = b.Width / 5f;
        for (int i = 0; i < 3; i++)
        {
            float h = b.Height * (0.35f + 0.25f * i);
            g.FillRectangle(fill, b.X + i * w * 1.9f, b.Bottom - h, w, h);
        }
        using var pen = new Pen(Color.White, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, new[] { new PointF(b.X, b.Y + b.Height * 0.42f), new PointF(b.X + b.Width * 0.45f, b.Y + b.Height * 0.12f), new PointF(b.Right, b.Y - 1) });
        g.DrawLines(pen, new[] { new PointF(b.Right - 7, b.Y - 1), new PointF(b.Right, b.Y - 1), new PointF(b.Right, b.Y + 6) });
    }
}
