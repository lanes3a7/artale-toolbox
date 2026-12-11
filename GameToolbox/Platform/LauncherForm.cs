using GameToolbox.Common;

namespace GameToolbox.Platform;

/// <summary>工具目錄：程式啟動時的主視窗。開啟工具時隱藏，工具關閉後再出現；關閉目錄即結束程式。</summary>
public sealed class LauncherForm : Form
{
    private const int Columns = 2;
    private const int Gap = 16;
    private const int HeaderHeight = 88;

    private readonly Dictionary<ITool, Form> _openWindows = new();

    public LauncherForm()
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"{AppShell.AppName} {AppShell.VersionText}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(250, 238, 210);
        Font = new Font("Microsoft JhengHei UI", 9);

        var cards = new List<ToolCard>();
        foreach (var tool in ToolRegistry.All)
        {
            var card = new ToolCard(tool);
            card.Click += (_, _) => OpenTool(tool);
            cards.Add(card);
        }
        cards.Add(new ToolCard(null));

        int rows = (cards.Count + Columns - 1) / Columns;
        var cardSize = ToolCard.LogicalSize;
        ClientSize = new Size(
            Gap + Columns * (cardSize.Width + Gap),
            HeaderHeight + Gap + rows * (cardSize.Height + Gap));

        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].Bounds = new Rectangle(
                Gap + (i % Columns) * (cardSize.Width + Gap),
                HeaderHeight + Gap + (i / Columns) * (cardSize.Height + Gap),
                cardSize.Width, cardSize.Height);
            Controls.Add(cards[i]);
        }

        var header = new WoodHeader(AppShell.AppName, $"選擇要使用的工具　·　{AppShell.VersionText}") { Dock = DockStyle.Top, Height = HeaderHeight };
        Controls.Add(header);
        ResumeLayout(true);
    }

    private void OpenTool(ITool tool)
    {
        if (_openWindows.TryGetValue(tool, out var existing) && !existing.IsDisposed)
        {
            existing.Activate();
            return;
        }

        var window = tool.CreateWindow();
        _openWindows[tool] = window;
        window.FormClosed += (_, _) =>
        {
            _openWindows.Remove(tool);
            if (_openWindows.Count == 0 && !AppShell.IsExiting)
            {
                Show();
                Activate();
            }
        };
        Hide();
        window.Show();
    }
}
