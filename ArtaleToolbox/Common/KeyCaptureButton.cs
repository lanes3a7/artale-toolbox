namespace ArtaleToolbox.Common;

/// <summary>
/// 設定熱鍵用的按鈕：點一下顯示「請按鍵…」，接著按下的鍵（可搭配 Ctrl / Shift / Alt）就成為新的值，Esc 取消。
/// 擷取期間攔下所有按鍵（含 Tab、Enter、方向鍵），不會被對話框拿去切換焦點或按下按鈕；焦點離開就取消。
/// </summary>
public sealed class KeyCaptureButton : Button
{
    private Keys _key;
    private bool _capturing;

    public KeyCaptureButton()
    {
        Width = 150;
        Height = 30;
        Anchor = AnchorStyles.Left;
        UpdateText();
    }

    /// <summary>目前設定的按鍵（含修飾鍵）。</summary>
    public Keys Key
    {
        get => _key;
        set
        {
            _key = value;
            UpdateText();
        }
    }

    public const string Hint = "點按鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，Esc 取消。";

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        _capturing = !_capturing;
        UpdateText();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        StopCapture();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled)
            StopCapture();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_capturing)
            return base.ProcessCmdKey(ref msg, keyData);
        Keys code = keyData & Keys.KeyCode;
        if (KeyNames.IsModifier(code))
            return true; // 只按修飾鍵時繼續等待
        if (code != Keys.Escape)
            _key = keyData;
        StopCapture();
        return true;
    }

    private void StopCapture()
    {
        if (!_capturing)
            return;
        _capturing = false;
        UpdateText();
    }

    private void UpdateText() => Text = _capturing ? "請按鍵…" : KeyNames.Format(_key);
}
