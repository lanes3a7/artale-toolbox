using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.BossTimer;

public sealed class BossTimerTool : ITool
{
    public string Name => "BOSS 技能計時";
    public string Description => "幫 BOSS 的技能冷卻計時：最多五個倒數器，各自的按鍵與秒數，可自動循環。";

    public Form CreateWindow() => new BossForm();

    /// <summary>白色王冠圖示。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 3f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        float l = b.X + 2, r = b.Right - 2, t = b.Y + 4, bt = b.Bottom - 4, w = r - l;
        var crown = new[]
        {
            new PointF(l, t + 6),
            new PointF(l + w * 0.27f, bt - (bt - t) * 0.45f),
            new PointF(l + w * 0.5f, t),
            new PointF(l + w * 0.73f, bt - (bt - t) * 0.45f),
            new PointF(r, t + 6),
            new PointF(r - 3, bt),
            new PointF(l + 3, bt),
        };
        g.DrawPolygon(pen, crown);
    }
}
