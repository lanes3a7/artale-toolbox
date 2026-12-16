using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>
/// 生怪倒數的按鍵設定，按「確定」時才寫回。
/// 編輯區與經驗效率的按鍵設定共用（<see cref="RespawnKeysPanel"/>），兩邊改的是同一份設定。
/// </summary>
public sealed class KeySettingsForm : ToolDialog
{
    private readonly RespawnKeysPanel _keys;

    public KeySettingsForm(Settings settings) : base("按鍵設定")
    {
        _keys = new RespawnKeysPanel(settings);
        var hint = ToolDialog.HintLabel(RespawnKeysPanel.Hint + "\n" + KeyCaptureButton.Hint + "\n" +
                                        "設定視窗開著時不會觸發重置。經驗效率浮窗裡的生怪倒數也使用這組按鍵。");
        hint.MaximumSize = new Size(440, 0);
        SetContent(_keys, hint);
    }

    protected override bool TryCommit()
    {
        if (_keys.Validate() is { } problem)
            return Warn(problem);
        _keys.Apply();
        return true;
    }
}
