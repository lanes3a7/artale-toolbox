using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>
/// 生怪倒數按鍵的編輯區（按一下重置、連按重置、連按次數）。生怪倒數的按鍵設定與經驗效率的按鍵設定共用，
/// 兩邊改的是同一份 <see cref="Settings"/>，不會有兩套按鍵。按「確定」時先 <see cref="Validate"/> 再 <see cref="Apply"/>。
/// </summary>
public sealed class RespawnKeysPanel : TableLayoutPanel
{
    private readonly Settings _settings;
    private readonly KeyCaptureButton _singleKey = new();
    private readonly KeyCaptureButton _doubleKey = new();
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

    /// <summary>「連按重置」的說明文字，給宿主放在提示裡。</summary>
    public const string Hint = "「連按重置」不限間隔，累積按到設定的次數（2～10 下）就觸發，重置後重新計數。";

    public RespawnKeysPanel(Settings settings)
    {
        _settings = settings;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnCount = 3;

        _singleKey.Key = settings.ResetKey;
        _doubleKey.Key = settings.DoubleResetKey;
        _singleEnabled.Checked = settings.SingleResetEnabled;
        _doubleEnabled.Checked = settings.DoubleResetEnabled;
        _pressCount.Value = settings.PressCount;
        _singleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _doubleEnabled.CheckedChanged += (_, _) => SyncEnabled();
        SyncEnabled();

        Controls.Add(ToolDialog.FieldLabel("按一下重置"));
        Controls.Add(_singleKey);
        Controls.Add(_singleEnabled);
        Controls.Add(ToolDialog.FieldLabel("連按重置"));
        Controls.Add(_doubleKey);
        Controls.Add(_doubleEnabled);
        Controls.Add(ToolDialog.FieldLabel("連按次數"));
        var countRow = ToolDialog.Row(_pressCount, ToolDialog.FieldLabel("下"));
        Controls.Add(countRow);
        SetColumnSpan(countRow, 2);
    }

    /// <summary>目前編輯中、有啟用的生怪按鍵（檢查和其他熱鍵衝突用）。</summary>
    public IEnumerable<Keys> ActiveKeys
    {
        get
        {
            if (_singleEnabled.Checked) yield return _singleKey.Key;
            if (_doubleEnabled.Checked) yield return _doubleKey.Key;
        }
    }

    private void SyncEnabled()
    {
        _singleKey.Enabled = _singleEnabled.Checked;
        _doubleKey.Enabled = _doubleEnabled.Checked;
        _pressCount.Enabled = _doubleEnabled.Checked;
    }

    /// <summary>檢查設定是否可用；有問題回傳要顯示的訊息。</summary>
    public string? Validate() =>
        _singleEnabled.Checked && _doubleEnabled.Checked && _singleKey.Key == _doubleKey.Key
            ? "「按一下重置」與「連按重置」不能設定成同一個鍵，\n否則按第一下時就會重置。"
            : null;

    /// <summary>寫回並存檔。</summary>
    public void Apply()
    {
        _settings.ResetKey = _singleKey.Key;
        _settings.SingleResetEnabled = _singleEnabled.Checked;
        _settings.DoubleResetKey = _doubleKey.Key;
        _settings.DoubleResetEnabled = _doubleEnabled.Checked;
        _settings.DoubleResetCount = (int)_pressCount.Value;
        _settings.Save();
    }
}
