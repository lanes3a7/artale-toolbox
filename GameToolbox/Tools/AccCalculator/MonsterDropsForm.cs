namespace GameToolbox.Tools.AccCalculator;

/// <summary>顯示一隻怪物的出沒地圖與掉落物（可選取複製）。</summary>
public sealed class MonsterDropsForm : Form
{
    public MonsterDropsForm(Monster m)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Text = $"{m.Name}（Lv.{m.Level}）的掉落物與出沒地圖";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(420, 560);
        MinimumSize = new Size(320, 300);

        var text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            BorderStyle = BorderStyle.None,
            Text = Describe(m),
        };
        var note = new Label
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            Height = 44,
            Padding = new Padding(8, 4, 8, 4),
            ForeColor = Color.DimGray,
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Text = "資料整理自 a2983456456/artale-drop（玩家維護）。掉落率未公開，「未驗證」是尚未經玩家確認的掉落，實際以遊戲內為準。",
        };
        var frame = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 4, 0), BackColor = Color.White };
        frame.Controls.Add(text);
        Controls.Add(frame);
        Controls.Add(note);
        // 開啟時不要整段反白
        Shown += (_, _) => text.Select(0, 0);
    }

    private static string Describe(Monster m)
    {
        var lines = new List<string>();
        var maps = m.Maps ?? Array.Empty<string>();
        lines.Add($"【出沒地圖】{(maps.Length == 0 ? "　無資料" : $"（{maps.Length}）")}");
        lines.AddRange(maps.Select(x => "・" + x));
        lines.Add("");

        var drops = m.Drops ?? Array.Empty<string>();
        var unverified = new HashSet<string>(m.UnverifiedDrops ?? Array.Empty<string>());
        lines.Add($"【掉落物】{(drops.Length == 0 ? "　無資料" : $"（{drops.Length}）")}");
        lines.AddRange(drops.Select(x => "・" + x + (unverified.Contains(x) ? "　〔未驗證〕" : "")));
        return string.Join(Environment.NewLine, lines);
    }
}
