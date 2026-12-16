using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.ExpTracker;

public sealed class ExpTrackerTool : ITool
{
    public string Name => "經驗效率";
    public string Description => "選好遊戲視窗，自動讀經驗值，浮窗即時顯示每 10 分鐘經驗與預估升級時間。";

    public Form CreateWindow() => new TrackerForm();

    /// <summary>白色上升折線圖示。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float l = b.X + 2, r = b.Right - 2, t = b.Y + 2, bt = b.Bottom - 2;
        g.DrawLine(pen, l, t, l, bt);   // 縱軸
        g.DrawLine(pen, l, bt, r, bt);  // 橫軸
        g.DrawLines(pen, new[]
        {
            new PointF(l + 4, bt - 6),
            new PointF(l + (r - l) * 0.38f, bt - (bt - t) * 0.38f),
            new PointF(l + (r - l) * 0.6f, bt - (bt - t) * 0.28f),
            new PointF(r - 2, t + 4),
        });
        g.DrawLines(pen, new[] { new PointF(r - 9, t + 3), new PointF(r - 2, t + 4), new PointF(r - 3, t + 11) }); // 箭頭
    }
}
