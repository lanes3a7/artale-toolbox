namespace GameToolbox.Tools.RespawnTimer;

/// <summary>
/// 生怪倒數的按鍵設定。點按鍵欄位後按下新按鍵即可設定（可搭配 Ctrl/Shift/Alt，Esc 取消），按「確定」時才寫回。
/// 編輯區與經驗效率的按鍵設定共用（<see cref="RespawnKeysPanel"/>），兩邊改的是同一份設定。
/// </summary>
public sealed class KeySettingsForm : Form
{
    private readonly RespawnKeysPanel _keys;

    public KeySettingsForm(Settings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _keys = new RespawnKeysPanel(settings);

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

        var hint = new Label
        {
            Text = RespawnKeysPanel.Hint + "\n點按鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，Esc 取消。\n" +
                   "設定視窗開著時不會觸發重置。經驗效率浮窗裡的生怪倒數也使用這組按鍵。",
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

        // 外層自動大小版面，讓視窗依內容撐開（子控制項不可用 Dock，否則會反過來被視窗寬度限制）
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(_keys);
        root.Controls.Add(hint);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    /// <summary>擷取中時攔下所有按鍵（含 Tab、Enter、方向鍵），避免被對話框拿去切換焦點或按下按鈕。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        _keys.TryCaptureKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    private void OnOk(object? sender, EventArgs e)
    {
        if (_keys.Validate() is { } problem)
        {
            MessageBox.Show(this, problem, "按鍵設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _keys.Apply();
        DialogResult = DialogResult.OK;
        Close();
    }
}
