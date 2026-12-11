using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>
/// 綁定重置鍵的對話框。點按鍵欄位後按下新按鍵即可設定（可搭配 Ctrl/Shift/Alt，Esc 取消）。
/// 按「確定」時才寫回 Settings。
/// </summary>
public sealed class KeySettingsForm : Form
{
    private readonly Settings _settings;
    private readonly Button _singleKeyButton = NewKeyButton();
    private readonly Button _doubleKeyButton = NewKeyButton();
    private readonly CheckBox _singleEnabled = new() { Text = "啟用", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly CheckBox _doubleEnabled = new() { Text = "啟用", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown _pressCount = new()
    {
        Minimum = Settings.MinPressCount,
        Maximum = Settings.MaxPressCount,
        Width = 60,
        TextAlign = HorizontalAlignment.Center,
        Anchor = AnchorStyles.Left,
    };
    private Keys _singleKey;
    private Keys _doubleKey;
    private Button? _capturing;

    public KeySettingsForm(Settings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;
        _singleKey = settings.ResetKey;
        _doubleKey = settings.DoubleResetKey;

        Text = "按鍵設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);

        _singleEnabled.Checked = settings.SingleResetEnabled;
        _doubleEnabled.Checked = settings.DoubleResetEnabled;
        _pressCount.Value = settings.PressCount;

        _singleKeyButton.Click += (_, _) => BeginCapture(_singleKeyButton);
        _doubleKeyButton.Click += (_, _) => BeginCapture(_doubleKeyButton);
        _singleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _doubleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        RefreshKeyText();
        SyncEnabled();

        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3 };
        grid.Controls.Add(NewLabel("按一下重置"));
        grid.Controls.Add(_singleKeyButton);
        grid.Controls.Add(_singleEnabled);
        grid.Controls.Add(NewLabel("連按重置"));
        grid.Controls.Add(_doubleKeyButton);
        grid.Controls.Add(_doubleEnabled);
        grid.Controls.Add(NewLabel("　連按次數"));
        var countRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        countRow.Controls.Add(_pressCount);
        countRow.Controls.Add(NewLabel("下"));
        grid.Controls.Add(countRow);
        grid.SetColumnSpan(countRow, 2);

        var hint = new Label
        {
            Text = "「連按重置」不限間隔，累積按到設定的次數（2～10 下）就觸發，\n重置後重新計數。\n點按鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，\nEsc 取消。設定視窗開著時不會觸發重置。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(hint);
        grid.SetColumnSpan(hint, 3);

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

        // 外層自動大小版面，讓視窗依內容撐開（子控制項不可用 Dock，否則會反過來被視窗寬度限制）
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(grid);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    private static Button NewKeyButton() => new() { Width = 150, Height = 30, Anchor = AnchorStyles.Left };

    private static Label NewLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) };

    private void BeginCapture(Button button)
    {
        _capturing = button;
        RefreshKeyText();
    }

    /// <summary>擷取中時攔下所有按鍵（含 Tab、Enter、方向鍵），避免被對話框拿去切換焦點或按下按鈕。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturing is null)
            return base.ProcessCmdKey(ref msg, keyData);

        Keys code = keyData & Keys.KeyCode;
        if (KeyNames.IsModifier(code))
            return true; // 只按修飾鍵時繼續等待

        if (code != Keys.Escape)
        {
            if (_capturing == _singleKeyButton) _singleKey = keyData;
            else _doubleKey = keyData;
        }
        _capturing = null;
        RefreshKeyText();
        return true;
    }

    private void RefreshKeyText()
    {
        _singleKeyButton.Text = _capturing == _singleKeyButton ? "請按鍵…" : KeyNames.Format(_singleKey);
        _doubleKeyButton.Text = _capturing == _doubleKeyButton ? "請按鍵…" : KeyNames.Format(_doubleKey);
    }

    private void SyncEnabled()
    {
        _singleKeyButton.Enabled = _singleEnabled.Checked;
        _doubleKeyButton.Enabled = _doubleEnabled.Checked;
        _pressCount.Enabled = _doubleEnabled.Checked;
        if (_capturing is { Enabled: false })
        {
            _capturing = null;
            RefreshKeyText();
        }
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (_singleEnabled.Checked && _doubleEnabled.Checked && _singleKey == _doubleKey)
        {
            MessageBox.Show(this, "「按一下」與「連按」不能設定成同一個鍵，\n否則按第一下時就會重置。", "按鍵設定",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settings.ResetKey = _singleKey;
        _settings.SingleResetEnabled = _singleEnabled.Checked;
        _settings.DoubleResetKey = _doubleKey;
        _settings.DoubleResetEnabled = _doubleEnabled.Checked;
        _settings.DoubleResetCount = (int)_pressCount.Value;
        _settings.Save();

        DialogResult = DialogResult.OK;
        Close();
    }
}
