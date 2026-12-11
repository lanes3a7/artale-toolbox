using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>
/// 生怪倒數按鍵的編輯區（按一下重置、連按重置、連按次數）。生怪倒數的按鍵設定與經驗效率的按鍵設定共用，
/// 兩邊改的是同一份 <see cref="Settings"/>，不會有兩套按鍵。
/// <para>按鍵擷取需要宿主視窗在 ProcessCmdKey 呼叫 <see cref="TryCaptureKey"/>；按「確定」時先 <see cref="Validate"/> 再 <see cref="Apply"/>。</para>
/// </summary>
public sealed class RespawnKeysPanel : TableLayoutPanel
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

    /// <summary>開始等待使用者按新按鍵時觸發（宿主可藉此取消其他欄位的等待）。</summary>
    public event EventHandler? CaptureStarted;

    public RespawnKeysPanel(Settings settings)
    {
        _settings = settings;
        _singleKey = settings.ResetKey;
        _doubleKey = settings.DoubleResetKey;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnCount = 3;

        _singleEnabled.Checked = settings.SingleResetEnabled;
        _doubleEnabled.Checked = settings.DoubleResetEnabled;
        _pressCount.Value = settings.PressCount;

        _singleKeyButton.Click += (_, _) => BeginCapture(_singleKeyButton);
        _doubleKeyButton.Click += (_, _) => BeginCapture(_doubleKeyButton);
        _singleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _doubleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        RefreshKeyText();
        SyncEnabled();

        Controls.Add(NewLabel("按一下重置"));
        Controls.Add(_singleKeyButton);
        Controls.Add(_singleEnabled);
        Controls.Add(NewLabel("連按重置"));
        Controls.Add(_doubleKeyButton);
        Controls.Add(_doubleEnabled);
        Controls.Add(NewLabel("　連按次數"));
        var countRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        countRow.Controls.Add(_pressCount);
        countRow.Controls.Add(NewLabel("下"));
        Controls.Add(countRow);
        SetColumnSpan(countRow, 2);
    }

    /// <summary>「連按重置」的說明文字，給宿主放在提示裡。</summary>
    public const string Hint = "「連按重置」不限間隔，累積按到設定的次數（2～10 下）就觸發，重置後重新計數。";

    /// <summary>目前編輯中、有啟用的生怪按鍵（檢查和其他熱鍵衝突用）。</summary>
    public IEnumerable<Keys> ActiveKeys
    {
        get
        {
            if (_singleEnabled.Checked) yield return _singleKey;
            if (_doubleEnabled.Checked) yield return _doubleKey;
        }
    }

    public static Button NewKeyButton() => new() { Width = 150, Height = 30, Anchor = AnchorStyles.Left };

    public static Label NewLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) };

    private void BeginCapture(Button button)
    {
        _capturing = button;
        RefreshKeyText();
        CaptureStarted?.Invoke(this, EventArgs.Empty);
    }

    public void CancelCapture()
    {
        _capturing = null;
        RefreshKeyText();
    }

    /// <summary>正在等待新按鍵時接收按鍵（Esc 取消），回傳是否已處理。</summary>
    public bool TryCaptureKey(Keys keyData)
    {
        if (_capturing is null)
            return false;
        Keys code = keyData & Keys.KeyCode;
        if (KeyNames.IsModifier(code))
            return true; // 只按修飾鍵時繼續等待
        if (code != Keys.Escape)
        {
            if (_capturing == _singleKeyButton) _singleKey = keyData;
            else _doubleKey = keyData;
        }
        CancelCapture();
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
            CancelCapture();
    }

    /// <summary>檢查設定是否可用；有問題回傳要顯示的訊息。</summary>
    public string? Validate() =>
        _singleEnabled.Checked && _doubleEnabled.Checked && _singleKey == _doubleKey
            ? "「按一下重置」與「連按重置」不能設定成同一個鍵，\n否則按第一下時就會重置。"
            : null;

    /// <summary>寫回並存檔。</summary>
    public void Apply()
    {
        _settings.ResetKey = _singleKey;
        _settings.SingleResetEnabled = _singleEnabled.Checked;
        _settings.DoubleResetKey = _doubleKey;
        _settings.DoubleResetEnabled = _doubleEnabled.Checked;
        _settings.DoubleResetCount = (int)_pressCount.Value;
        _settings.Save();
    }
}
