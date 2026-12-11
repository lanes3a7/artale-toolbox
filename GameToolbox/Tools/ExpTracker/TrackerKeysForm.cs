using GameToolbox.Common;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>設定「開始／暫停」與「重置」熱鍵。點按鍵欄位後按下新按鍵（可搭配 Ctrl/Shift/Alt，Esc 取消）。</summary>
public sealed class TrackerKeysForm : Form
{
    private readonly TrackerSettings _settings;
    private readonly Button _startButton = NewKeyButton();
    private readonly Button _resetButton = NewKeyButton();
    private Keys _startKey, _resetKey;
    private Button? _capturing;

    public TrackerKeysForm(TrackerSettings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;
        _startKey = settings.StartKey;
        _resetKey = settings.ResetKey;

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

        _startButton.Click += (_, _) => { _capturing = _startButton; RefreshText(); };
        _resetButton.Click += (_, _) => { _capturing = _resetButton; RefreshText(); };
        RefreshText();

        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        grid.Controls.Add(NewLabel("開始／暫停"));
        grid.Controls.Add(_startButton);
        grid.Controls.Add(NewLabel("重置"));
        grid.Controls.Add(_resetButton);
        var hint = new Label
        {
            Text = "點按鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，Esc 取消。\n設定視窗開著時不會觸發。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };
        grid.Controls.Add(hint);
        grid.SetColumnSpan(hint, 2);

        var ok = new Button { Text = "確定", AutoSize = true };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += OnOk;
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(grid);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    private static Button NewKeyButton() => new() { Width = 150, Height = 30, Anchor = AnchorStyles.Left };

    private static Label NewLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) };

    /// <summary>擷取中時攔下所有按鍵（含 Tab、Enter），避免被對話框拿去切換焦點或按下按鈕。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturing is null)
            return base.ProcessCmdKey(ref msg, keyData);
        Keys code = keyData & Keys.KeyCode;
        if (KeyNames.IsModifier(code))
            return true;
        if (code != Keys.Escape)
        {
            if (_capturing == _startButton) _startKey = keyData;
            else _resetKey = keyData;
        }
        _capturing = null;
        RefreshText();
        return true;
    }

    private void RefreshText()
    {
        _startButton.Text = _capturing == _startButton ? "請按鍵…" : KeyNames.Format(_startKey);
        _resetButton.Text = _capturing == _resetButton ? "請按鍵…" : KeyNames.Format(_resetKey);
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (_startKey == _resetKey)
        {
            MessageBox.Show(this, "「開始／暫停」與「重置」不能是同一個鍵。", "按鍵設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _settings.StartKey = _startKey;
        _settings.ResetKey = _resetKey;
        _settings.Save();
        DialogResult = DialogResult.OK;
        Close();
    }
}
