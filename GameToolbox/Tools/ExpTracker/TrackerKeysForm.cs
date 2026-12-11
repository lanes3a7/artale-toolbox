using GameToolbox.Common;
using GameToolbox.Tools.RespawnTimer;
using RespawnSettings = GameToolbox.Tools.RespawnTimer.Settings;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>
/// 經驗效率浮窗的按鍵設定：上半部是經驗效率的「開始／暫停」「重置」，下半部是生怪倒數的按鍵。
/// 生怪倒數的部分和生怪倒數工具改的是同一份設定，單獨開生怪倒數時也是這組按鍵，不會有兩套。
/// 點按鍵欄位後按下新按鍵（可搭配 Ctrl/Shift/Alt，Esc 取消），按「確定」時才寫回。
/// </summary>
public sealed class TrackerKeysForm : Form
{
    private readonly TrackerSettings _settings;
    private readonly RespawnKeysPanel _respawnKeys;
    private readonly Button _startButton = RespawnKeysPanel.NewKeyButton();
    private readonly Button _resetButton = RespawnKeysPanel.NewKeyButton();
    private Keys _startKey, _resetKey;
    private Button? _capturing;

    public TrackerKeysForm(TrackerSettings settings, RespawnSettings respawn)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;
        _startKey = settings.StartKey;
        _resetKey = settings.ResetKey;
        _respawnKeys = new RespawnKeysPanel(respawn);
        // 同一時間只等一個欄位的新按鍵
        _respawnKeys.CaptureStarted += (_, _) => { _capturing = null; RefreshText(); };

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

        _startButton.Click += (_, _) => BeginCapture(_startButton);
        _resetButton.Click += (_, _) => BeginCapture(_resetButton);
        RefreshText();

        var trackerKeys = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        trackerKeys.Controls.Add(RespawnKeysPanel.NewLabel("開始／暫停"));
        trackerKeys.Controls.Add(_startButton);
        trackerKeys.Controls.Add(RespawnKeysPanel.NewLabel("重置"));
        trackerKeys.Controls.Add(_resetButton);

        var hint = new Label
        {
            Text = RespawnKeysPanel.Hint + "\n生怪倒數的按鍵和生怪倒數工具共用，在這裡改，單獨開生怪倒數時也會套用。\n" +
                   "點按鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，Esc 取消。設定視窗開著時不會觸發。",
            AutoSize = true,
            MaximumSize = new Size(440, 0),
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };

        var ok = new Button { Text = "確定", AutoSize = true };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += OnOk;
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Right };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(SectionTitle("經驗效率"));
        root.Controls.Add(trackerKeys);
        root.Controls.Add(SectionTitle("生怪倒數"));
        root.Controls.Add(_respawnKeys);
        root.Controls.Add(hint);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    private static Label SectionTitle(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Microsoft JhengHei UI", 10, FontStyle.Bold),
        Margin = new Padding(3, 8, 3, 2),
    };

    private void BeginCapture(Button button)
    {
        _respawnKeys.CancelCapture();
        _capturing = button;
        RefreshText();
    }

    /// <summary>擷取中時攔下所有按鍵（含 Tab、Enter），避免被對話框拿去切換焦點或按下按鈕。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_respawnKeys.TryCaptureKey(keyData))
            return true;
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
        string? problem =
            _startKey == _resetKey ? "經驗效率的「開始／暫停」與「重置」不能是同一個鍵。"
            : _respawnKeys.Validate() is { } p ? p
            : _respawnKeys.ActiveKeys.Any(k => k == _startKey || k == _resetKey)
                ? "生怪倒數的按鍵不能和經驗效率的「開始／暫停」「重置」相同，\n否則按一個鍵會同時觸發兩邊。"
            : null;
        if (problem is not null)
        {
            MessageBox.Show(this, problem, "按鍵設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _settings.StartKey = _startKey;
        _settings.ResetKey = _resetKey;
        _settings.Save();
        _respawnKeys.Apply();
        DialogResult = DialogResult.OK;
        Close();
    }
}
