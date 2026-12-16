using ArtaleToolbox.Common;

namespace ArtaleToolbox.Platform;

/// <summary>工具目錄：程式啟動時的主視窗。開啟工具時隱藏，工具關閉後再出現；關閉目錄即結束程式。</summary>
public sealed class LauncherForm : Form
{
    private const int Columns = 2;
    private const int Gap = 16;
    private const int HeaderHeight = 88;

    private readonly Dictionary<ITool, Form> _openWindows = new();

    public LauncherForm()
    {
        Icon = ArtaleToolbox.Platform.AppShell.AppIcon;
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
        var notes = new WoodPillButton("版本資訊") { Size = new Size(76, 26) };
        notes.Location = new Point(ClientSize.Width - notes.Width - 10, 10);
        notes.Click += (_, _) => ShowReleaseNotes();
        header.Controls.Add(notes);
        Controls.Add(header);
        ResumeLayout(true);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
#if !SMOKE_TEST
        if (Updater.RecordRunAndCheckUpgraded())
            ShowReleaseNotes(); // 剛升級完：先讓使用者看這版更新了什麼
        _ = CheckForUpdateAsync();
#endif
    }

    private void ShowReleaseNotes()
    {
        using var form = new ReleaseNotesForm();
        form.ShowDialog(this);
    }

    /// <summary>啟動時在背景查新版；有新版才跳出詢問，查不到（沒網路等）就安靜略過。</summary>
    private async Task CheckForUpdateAsync()
    {
        var info = await Updater.CheckAsync(CancellationToken.None);
        if (info is null || IsDisposed || !Visible)
            return;
        using var form = new UpdateForm(info);
        form.ShowDialog(this);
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
