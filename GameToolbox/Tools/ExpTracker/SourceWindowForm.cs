using GameToolbox.Common;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>選擇要擷取的視窗：手機遊戲透過 Discord 分享螢幕時，選 Discord 觀看直播的視窗；電腦版直接選遊戲視窗。</summary>
public sealed class SourceWindowForm : Form
{
    private readonly ComboBox _windows = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380, DropDownWidth = 520 };

    public WindowInfo? Selected => _windows.SelectedItem as WindowInfo;

    public SourceWindowForm(TrackerSettings settings, IntPtr current)
    {
        Text = "選擇擷取視窗";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);

        var refresh = new Button { Text = "↻", Width = 34, Height = 28 };
        refresh.Click += (_, _) => Fill(settings, (Selected?.Handle) ?? current);
        Fill(settings, current);

        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(_windows);
        row.Controls.Add(refresh);

        var hint = new Label
        {
            Text = "手機遊戲：在電腦的 Discord 觀看自己分享的畫面，選 Discord 的視窗。\n" +
                   "直播畫面越大越好讀（建議全螢幕或彈出視窗放大），Discord 不能最小化。\n" +
                   "畫面下方的等級（LV.143）與黃色經驗值條要看得到。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };

        var ok = new Button { Text = "確定", AutoSize = true, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(row);
        root.Controls.Add(hint);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    private void Fill(TrackerSettings settings, IntPtr current)
    {
        var windows = WindowCapture.ListWindows();
        _windows.Items.Clear();
        _windows.Items.AddRange(windows.ToArray());
        _windows.SelectedItem = windows.FirstOrDefault(w => w.Handle == current) ?? GuessSource(windows, settings);
    }

    /// <summary>依上次選的視窗，或猜 Discord／遊戲視窗。</summary>
    public static WindowInfo? GuessSource(IReadOnlyList<WindowInfo> windows, TrackerSettings settings) =>
        windows.FirstOrDefault(w => w.Title == settings.SourceTitle && w.ProcessName == settings.SourceProcess)
        ?? windows.FirstOrDefault(w => settings.SourceProcess is not null && w.ProcessName == settings.SourceProcess)
        ?? windows.FirstOrDefault(w => w.ProcessName.Equals("Discord", StringComparison.OrdinalIgnoreCase))
        ?? windows.FirstOrDefault(w => w.ProcessName.Contains("Artale", StringComparison.OrdinalIgnoreCase)
                                    || w.Title.StartsWith("MapleStory", StringComparison.OrdinalIgnoreCase));
}
