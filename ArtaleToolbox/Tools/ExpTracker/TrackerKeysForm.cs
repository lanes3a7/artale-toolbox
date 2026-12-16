using ArtaleToolbox.Common;
using ArtaleToolbox.Tools.RespawnTimer;
using RespawnSettings = ArtaleToolbox.Tools.RespawnTimer.Settings;

namespace ArtaleToolbox.Tools.ExpTracker;

/// <summary>
/// 經驗效率浮窗的按鍵設定：上半部是經驗效率的「開始／暫停」「重置」，下半部是生怪倒數的按鍵。
/// 生怪倒數的部分和生怪倒數工具改的是同一份設定，單獨開生怪倒數時也是這組按鍵，不會有兩套。按「確定」時才寫回。
/// </summary>
public sealed class TrackerKeysForm : ToolDialog
{
    private readonly TrackerSettings _settings;
    private readonly RespawnKeysPanel _respawnKeys;
    private readonly KeyCaptureButton _start = new();
    private readonly KeyCaptureButton _reset = new();

    public TrackerKeysForm(TrackerSettings settings, RespawnSettings respawn) : base("按鍵設定")
    {
        _settings = settings;
        _start.Key = settings.StartKey;
        _reset.Key = settings.ResetKey;
        _respawnKeys = new RespawnKeysPanel(respawn);

        var trackerKeys = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
        trackerKeys.Controls.Add(FieldLabel("開始／暫停"));
        trackerKeys.Controls.Add(_start);
        trackerKeys.Controls.Add(FieldLabel("重置"));
        trackerKeys.Controls.Add(_reset);

        var hint = HintLabel(RespawnKeysPanel.Hint + "\n生怪倒數的按鍵和生怪倒數工具共用，在這裡改，單獨開生怪倒數時也會套用。\n" +
                             KeyCaptureButton.Hint + "設定視窗開著時不會觸發。");
        hint.MaximumSize = new Size(440, 0);

        SetContent(SectionTitle("經驗效率"), trackerKeys, SectionTitle("生怪倒數"), _respawnKeys, hint);
    }

    protected override bool TryCommit()
    {
        if (_start.Key == _reset.Key)
            return Warn("經驗效率的「開始／暫停」與「重置」不能是同一個鍵。");
        if (_respawnKeys.Validate() is { } problem)
            return Warn(problem);
        if (_respawnKeys.ActiveKeys.Any(k => k == _start.Key || k == _reset.Key))
            return Warn("生怪倒數的按鍵不能和經驗效率的「開始／暫停」「重置」相同，\n否則按一個鍵會同時觸發兩邊。");

        _settings.StartKey = _start.Key;
        _settings.ResetKey = _reset.Key;
        _settings.Save();
        _respawnKeys.Apply();
        return true;
    }
}
