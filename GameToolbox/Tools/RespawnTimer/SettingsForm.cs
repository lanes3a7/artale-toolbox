using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>編輯重生秒數的對話框。按「確定」時才寫回 Settings。</summary>
public sealed class SettingsForm : Form
{
    private readonly Settings _settings;
    private readonly NumericUpDown _first = NewSecondsBox();
    private readonly NumericUpDown _second = NewSecondsBox();
    private readonly NumericUpDown _third = NewSecondsBox();
    private readonly NumericUpDown _warn = NewSecondsBox();
    private readonly CheckBox _secondEnabled = new() { Text = "啟用", AutoSize = true };
    private readonly CheckBox _thirdEnabled = new() { Text = "啟用", AutoSize = true };

    public SettingsForm(Settings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;

        Text = "計時設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);

        _first.Value = ToDecimal(settings.FirstRespawnSeconds);
        _second.Value = ToDecimal(settings.SecondRespawnSeconds);
        _third.Value = ToDecimal(settings.ThirdRespawnSeconds);
        _warn.Value = ToDecimal(settings.WarnSeconds);
        _secondEnabled.Checked = settings.SecondEnabled;
        _thirdEnabled.Checked = settings.ThirdEnabled;

        _secondEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _thirdEnabled.CheckedChanged += (_, _) => SyncEnabled();
        SyncEnabled();

        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4 };
        AddRow(grid, "第一次重生", _first, null);
        AddRow(grid, "第二次重生", _second, _secondEnabled);
        AddRow(grid, "第三次重生", _third, _thirdEnabled);
        AddRow(grid, "剩幾秒轉紅", _warn, null);

        var hint = new Label
        {
            Text = "秒數都是從按下重置起算，需逐次遞增。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(hint);
        grid.SetColumnSpan(hint, 4);

        var ok = new Button { Text = "確定", AutoSize = true };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += OnOk;
        AcceptButton = ok;
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right,
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        // 外層再包一層自動大小的版面，讓視窗依內容撐開（子控制項不可用 Dock，否則會反過來被視窗寬度限制）
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(grid);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    private static NumericUpDown NewSecondsBox() => new()
    {
        Minimum = 1,
        Maximum = 3600,
        DecimalPlaces = 0,
        Width = 80,
        TextAlign = HorizontalAlignment.Right,
    };

    private static decimal ToDecimal(double v) => (decimal)Math.Clamp(v, 1, 3600);

    private static void AddRow(TableLayoutPanel grid, string label, NumericUpDown box, CheckBox? check)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) });
        grid.Controls.Add(box);
        grid.Controls.Add(new Label { Text = "秒", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 3) });
        if (check is null)
            grid.Controls.Add(new Label { AutoSize = true });
        else
            grid.Controls.Add(check);
    }

    private void SyncEnabled()
    {
        _second.Enabled = _secondEnabled.Checked;
        _third.Enabled = _thirdEnabled.Checked;
    }

    private void OnOk(object? sender, EventArgs e)
    {
        var times = new List<(string Name, decimal Value)> { ("第一次", _first.Value) };
        if (_secondEnabled.Checked) times.Add(("第二次", _second.Value));
        if (_thirdEnabled.Checked) times.Add(("第三次", _third.Value));

        for (int i = 1; i < times.Count; i++)
        {
            if (times[i].Value <= times[i - 1].Value)
            {
                MessageBox.Show(this, $"{times[i].Name}重生時間必須大於{times[i - 1].Name}。", "計時設定",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        _settings.FirstRespawnSeconds = (double)_first.Value;
        _settings.SecondRespawnSeconds = (double)_second.Value;
        _settings.ThirdRespawnSeconds = (double)_third.Value;
        _settings.SecondEnabled = _secondEnabled.Checked;
        _settings.ThirdEnabled = _thirdEnabled.Checked;
        _settings.WarnSeconds = (double)_warn.Value;
        _settings.Save();

        DialogResult = DialogResult.OK;
        Close();
    }
}
