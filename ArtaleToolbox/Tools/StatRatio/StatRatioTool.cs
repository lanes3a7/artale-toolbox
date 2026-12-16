using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.StatRatio;

public sealed class StatRatioTool : ITool
{
    public string Name => "屬攻比計算機";
    public string Description => "選武器、填表攻與攻擊力，算出 1 攻擊力等於幾點主屬性，並比較兩種配裝。";

    public Form CreateWindow() => new StatRatioForm();

    /// <summary>白色天平：中柱、橫桿與兩個秤盤。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        using var pen = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = b.X + b.Width / 2, top = b.Y + b.Height * 0.12f, beam = b.Y + b.Height * 0.25f, bottom = b.Bottom - b.Height * 0.06f;
        float left = b.X + b.Width * 0.12f, right = b.Right - b.Width * 0.12f, pan = b.Y + b.Height * 0.62f, w = b.Width * 0.17f;
        g.DrawLine(pen, cx, top, cx, bottom);
        g.DrawLine(pen, cx - b.Width * 0.22f, bottom, cx + b.Width * 0.22f, bottom);
        g.DrawLine(pen, left, beam, right, beam);
        foreach (float x in new[] { left, right })
        {
            g.DrawLine(pen, x, beam, x - w, pan);
            g.DrawLine(pen, x, beam, x + w, pan);
            g.DrawArc(pen, x - w, pan - w * 0.6f, w * 2, w * 1.2f, 0, 180);
        }
    }
}
