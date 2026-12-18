using System.Drawing.Drawing2D;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.PartyExp;

public sealed class PartyExpTool : ITool
{
    public string Name => "吸趴經驗分配";
    public string Description => "帶練時填隊員等級與經驗加倍，算每個人打一隻怪分到多少經驗。";

    public Form CreateWindow() => new PartyExpForm();

    /// <summary>白色的三個人（中間的大一點）。</summary>
    public void DrawIcon(Graphics g, RectangleF b)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Color.White);
        float s = Math.Min(b.Width, b.Height);
        void Person(float cx, float scale)
        {
            float head = s * 0.2f * scale, bodyW = s * 0.36f * scale, bodyH = s * 0.24f * scale;
            float bottom = b.Y + b.Height / 2 + s * 0.38f;
            g.FillPie(brush, cx - bodyW / 2, bottom - bodyH, bodyW, bodyH * 2, 180, 180);
            g.FillEllipse(brush, cx - head / 2, bottom - bodyH - head * 1.1f, head, head);
        }
        float mid = b.X + b.Width / 2;
        Person(mid - s * 0.3f, 0.8f);
        Person(mid + s * 0.3f, 0.8f);
        Person(mid, 1.05f);
    }
}
