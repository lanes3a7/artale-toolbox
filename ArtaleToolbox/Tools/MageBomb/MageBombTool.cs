using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.MageBomb;

public sealed class MageBombTool : ITool
{
    public string Name => "大法炸怪魔攻需求";
    public string Description => "填魔攻、智力與大招等級，算每隻怪幾下打死需要多少魔攻與打死機率。";

    public Form CreateWindow() => new MageBombForm();

    /// <summary>白色雪花（三條交叉線加末端分岔）。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2, r = Math.Min(b.Width, b.Height) * 0.46f;
        for (int k = 0; k < 3; k++)
        {
            double a = Math.PI / 2 + k * Math.PI / 3;
            float dx = (float)(Math.Cos(a) * r), dy = (float)(Math.Sin(a) * r);
            g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
            foreach (int sign in new[] { 1, -1 })
            {
                float ex = cx + sign * dx * 0.62f, ey = cy + sign * dy * 0.62f;
                foreach (double off in new[] { 0.55, -0.55 })
                {
                    double ba = a + (sign > 0 ? 0 : Math.PI) + Math.PI + off;
                    g.DrawLine(pen, ex, ey, ex - (float)(Math.Cos(ba) * r * 0.3), ey - (float)(Math.Sin(ba) * r * 0.3));
                }
            }
        }
    }
}
