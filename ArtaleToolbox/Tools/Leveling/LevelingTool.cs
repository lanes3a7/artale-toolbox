using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.Leveling;

public sealed class LevelingTool : ITool
{
    public string Name => "有效輸出經驗比較";
    public string Description => "填表攻與兩招技能，比較打各種怪每次攻擊的經驗，算出換怪門檻。";

    public Form CreateWindow() => new LevelingForm();

    /// <summary>白色向上箭頭（升級）加底下的長條。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = b.X + b.Width / 2;
        float top = b.Y + b.Height * 0.08f, bottom = b.Y + b.Height * 0.7f, arm = b.Width * 0.28f;
        g.DrawLine(pen, cx, bottom, cx, top);
        g.DrawLines(pen, new[] { new PointF(cx - arm, top + arm), new PointF(cx, top), new PointF(cx + arm, top + arm) });
        g.DrawLine(pen, b.X + b.Width * 0.15f, b.Bottom - b.Height * 0.08f, b.Right - b.Width * 0.15f, b.Bottom - b.Height * 0.08f);
    }
}
