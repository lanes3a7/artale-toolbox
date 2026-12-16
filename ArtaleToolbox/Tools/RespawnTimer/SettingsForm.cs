using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>
/// 編輯重生秒數與秒數方案的對話框。上方方案列見 <see cref="PresetPicker{T}"/>；
/// 按「確定」套用選到的方案，並把欄位的秒數存回這個方案，按「取消」全部不算。
/// </summary>
public sealed class SettingsForm : ToolDialog
{
    private readonly Settings _settings;
    private readonly PresetPicker<RespawnPreset> _presets;
    private readonly NumericUpDown _first = NewSecondsBox();
    private readonly NumericUpDown _second = NewSecondsBox();
    private readonly NumericUpDown _third = NewSecondsBox();
    private readonly NumericUpDown _warn = NewSecondsBox();
    private readonly CheckBox _secondEnabled = new() { Text = "啟用", AutoSize = true };
    private readonly CheckBox _thirdEnabled = new() { Text = "啟用", AutoSize = true };

    public SettingsForm(Settings settings) : base("計時設定")
    {
        _settings = settings;
        _secondEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _thirdEnabled.CheckedChanged += (_, _) => SyncEnabled();

        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4 };
        AddRow(grid, "第一次重生", _first, null);
        AddRow(grid, "第二次重生", _second, _secondEnabled);
        AddRow(grid, "第三次重生", _third, _thirdEnabled);
        AddRow(grid, "剩幾秒轉紅", _warn, null);

        // 欄位先顯示目前使用中的秒數，方案列再選中目前的方案（會把方案的值帶進欄位）
        ShowValues(RespawnPreset.From(settings.ActivePreset ?? "", settings));
        _presets = new PresetPicker<RespawnPreset>(settings.Presets, settings.ActivePreset,
            name => new RespawnPreset { Name = name }, StoreValues, ShowValues, ValidateTimes);

        SetContent(_presets, grid,
            HintLabel("秒數都是從按下重置起算，需逐次遞增。\n按「確定」套用選到的方案，並把上面的秒數存進這個方案。"));
    }

    private static NumericUpDown NewSecondsBox() => new()
    {
        Minimum = 1,
        Maximum = 3600,
        Width = 80,
        TextAlign = HorizontalAlignment.Right,
    };

    private static decimal ToDecimal(double v) => (decimal)Math.Clamp(v, 1, 3600);

    private static void AddRow(TableLayoutPanel grid, string label, NumericUpDown box, CheckBox? check)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) });
        grid.Controls.Add(box);
        grid.Controls.Add(new Label { Text = "秒", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 3) });
        grid.Controls.Add(check ?? (Control)new Label { AutoSize = true });
    }

    private void SyncEnabled()
    {
        _second.Enabled = _secondEnabled.Checked;
        _third.Enabled = _thirdEnabled.Checked;
    }

    private void ShowValues(RespawnPreset p)
    {
        _first.Value = ToDecimal(p.FirstRespawnSeconds);
        _second.Value = ToDecimal(p.SecondRespawnSeconds);
        _third.Value = ToDecimal(p.ThirdRespawnSeconds);
        _warn.Value = ToDecimal(p.WarnSeconds);
        _secondEnabled.Checked = p.SecondEnabled;
        _thirdEnabled.Checked = p.ThirdEnabled;
        SyncEnabled();
    }

    private void StoreValues(RespawnPreset p)
    {
        p.FirstRespawnSeconds = (double)_first.Value;
        p.SecondRespawnSeconds = (double)_second.Value;
        p.ThirdRespawnSeconds = (double)_third.Value;
        p.SecondEnabled = _secondEnabled.Checked;
        p.ThirdEnabled = _thirdEnabled.Checked;
        p.WarnSeconds = (double)_warn.Value;
    }

    /// <summary>檢查秒數逐次遞增；有問題時顯示訊息並回傳 false。</summary>
    private bool ValidateTimes()
    {
        var times = new List<(string Name, decimal Value)> { ("第一次", _first.Value) };
        if (_secondEnabled.Checked) times.Add(("第二次", _second.Value));
        if (_thirdEnabled.Checked) times.Add(("第三次", _third.Value));
        for (int i = 1; i < times.Count; i++)
            if (times[i].Value <= times[i - 1].Value)
                return Warn($"{times[i].Name}重生時間必須大於{times[i - 1].Name}。");
        return true;
    }

    protected override bool TryCommit()
    {
        if (!ValidateTimes() || _presets.StoreSelected() is not { } selected)
            return false;
        _settings.Presets = _presets.Presets;
        _settings.ApplyPreset(selected); // 套用並存檔
        return true;
    }
}
