using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.RespawnTimer;

public sealed class RespawnTimerTool : ITool
{
    public string Name => "重生計時器";
    public string Description => "按下重置鍵開始倒數，提醒下一次怪物重生的時間。";

    public Form CreateWindow() => new TimerForm();

    /// <summary>白色碼錶圖示。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float d = b.Width * 0.82f;
        var face = new RectangleF(b.X + (b.Width - d) / 2, b.Bottom - d, d, d);
        g.DrawEllipse(pen, face);

        float cx = face.X + face.Width / 2, cy = face.Y + face.Height / 2;
        g.DrawLine(pen, cx, face.Y - 1, cx, b.Y + 1);                    // 上方按鈕柄
        g.DrawLine(pen, cx - 4, b.Y + 1, cx + 4, b.Y + 1);               // 按鈕
        g.DrawLine(pen, cx, cy, cx, cy - d * 0.28f);                     // 指針
        g.DrawLine(pen, cx, cy, cx + d * 0.2f, cy + d * 0.08f);
    }
}
