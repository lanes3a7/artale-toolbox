using GameToolbox.Common;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>
/// 編輯重生秒數與秒數方案的對話框。
/// <para>
/// 上方選方案會把該方案的秒數帶進下面的欄位；按「確定」時套用選到的方案，並把欄位的秒數存回這個方案。
/// 「另存新方案」用目前欄位的秒數新增一個方案；「刪除」移除選到的方案（至少保留一個）。
/// 方案的新增、刪除、修改都要按「確定」才會生效，按「取消」全部不算。
/// </para>
/// </summary>
public sealed class SettingsForm : Form
{
    private readonly Settings _settings;
    private readonly List<RespawnPreset> _presets; // 編輯中的副本，按「確定」才寫回
    private readonly ComboBox _presetBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Anchor = AnchorStyles.Left };
    private readonly Button _deleteButton = new() { Text = "刪除", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown _first = NewSecondsBox();
    private readonly NumericUpDown _second = NewSecondsBox();
    private readonly NumericUpDown _third = NewSecondsBox();
    private readonly NumericUpDown _warn = NewSecondsBox();
    private readonly CheckBox _secondEnabled = new() { Text = "啟用", AutoSize = true };
    private readonly CheckBox _thirdEnabled = new() { Text = "啟用", AutoSize = true };
    private RespawnPreset? _shown; // 欄位目前顯示的方案

    public SettingsForm(Settings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;
        _presets = settings.Presets.Select(p => p.Clone()).ToList();

        Text = "計時設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);

        _secondEnabled.CheckedChanged += (_, _) => SyncEnabled();
        _thirdEnabled.CheckedChanged += (_, _) => SyncEnabled();

        // 方案列
        var saveAs = new Button { Text = "另存新方案…", AutoSize = true, Anchor = AnchorStyles.Left };
        saveAs.Click += (_, _) => SaveAsNewPreset();
        _deleteButton.Click += (_, _) => DeletePreset();
        _presetBox.SelectedIndexChanged += (_, _) => OnPresetSelected();
        var presetRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
        presetRow.Controls.Add(new Label { Text = "方案", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) });
        presetRow.Controls.Add(_presetBox);
        presetRow.Controls.Add(saveAs);
        presetRow.Controls.Add(_deleteButton);

        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4 };
        AddRow(grid, "第一次重生", _first, null);
        AddRow(grid, "第二次重生", _second, _secondEnabled);
        AddRow(grid, "第三次重生", _third, _thirdEnabled);
        AddRow(grid, "剩幾秒轉紅", _warn, null);

        var hint = new Label
        {
            Text = "秒數都是從按下重置起算，需逐次遞增。\n按「確定」套用選到的方案，並把上面的秒數存進這個方案。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(3, 8, 3, 8),
        };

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

        // 外層再包一層自動大小的版面，讓視窗依內容撐開（子控制項不可用 Dock，否則會反過來被視窗寬度限制）
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(presetRow);
        root.Controls.Add(grid);
        root.Controls.Add(hint);
        root.Controls.Add(buttons);
        Controls.Add(root);

        // 欄位先顯示目前使用中的秒數，再選中目前的方案
        ShowValues(RespawnPreset.From(settings.ActivePreset ?? "", settings));
        RefreshPresetBox(_presets.FirstOrDefault(p => p.Name == settings.ActivePreset) ?? _presets.FirstOrDefault());
    }

    private static NumericUpDown NewSecondsBox() => new()
    {
        Minimum = 1,
        Maximum = 3600,
        DecimalPlaces = 0,
        Width = 80,
        TextAlign = HorizontalAlignment.Right,
    };

    private static decimal ToDecimal(double v) => (decimal)Math.Clamp(v, 1, 3600);

    private static void AddRow(TableLayoutPanel grid, string label, NumericUpDown box, CheckBox? check)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) });
        grid.Controls.Add(box);
        grid.Controls.Add(new Label { Text = "秒", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 3) });
        if (check is null)
            grid.Controls.Add(new Label { AutoSize = true });
        else
            grid.Controls.Add(check);
    }

    private void SyncEnabled()
    {
        _second.Enabled = _secondEnabled.Checked;
        _third.Enabled = _thirdEnabled.Checked;
    }

    private void RefreshPresetBox(RespawnPreset? select)
    {
        _presetBox.BeginUpdate();
        _presetBox.Items.Clear();
        _presetBox.Items.AddRange(_presets.ToArray());
        _presetBox.EndUpdate();
        _shown = null;
        if (select is not null)
            _presetBox.SelectedItem = select;
        _deleteButton.Enabled = _presets.Count > 1;
    }

    /// <summary>換方案前，先把欄位的秒數記回原本顯示的方案，切回來時不會遺失剛改的值。</summary>
    private void OnPresetSelected()
    {
        if (_presetBox.SelectedItem is not RespawnPreset preset || ReferenceEquals(preset, _shown))
            return;
        if (_shown is not null)
            StoreValues(_shown);
        ShowValues(preset);
        _shown = preset;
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
        {
            if (times[i].Value <= times[i - 1].Value)
            {
                MessageBox.Show(this, $"{times[i].Name}重生時間必須大於{times[i - 1].Name}。", "計時設定",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
        return true;
    }

    private void SaveAsNewPreset()
    {
        if (!ValidateTimes())
            return;
        string? name = PresetNameForm.Ask(this, "");
        if (name is null)
            return;

        var existing = _presets.FirstOrDefault(p => p.Name == name);
        if (existing is not null && MessageBox.Show(this, $"已經有「{name}」方案，要用目前的秒數覆蓋嗎？", "另存新方案",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        // 原本選的方案保持不變：欄位的秒數只存進新方案
        var preset = existing ?? new RespawnPreset { Name = name };
        StoreValues(preset);
        if (existing is null)
            _presets.Add(preset);
        RefreshPresetBox(preset);
    }

    private void DeletePreset()
    {
        if (_presetBox.SelectedItem is not RespawnPreset preset || _presets.Count <= 1)
            return;
        if (MessageBox.Show(this, $"要刪除「{preset.Name}」方案嗎？", "刪除方案", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        int index = _presets.IndexOf(preset);
        _presets.Remove(preset);
        _shown = null;
        var next = _presets[Math.Min(index, _presets.Count - 1)];
        RefreshPresetBox(next);
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (!ValidateTimes())
            return;
        if (_presetBox.SelectedItem is not RespawnPreset selected)
            return;

        StoreValues(selected);
        _settings.Presets = _presets;
        _settings.ApplyPreset(selected); // 套用並存檔

        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>輸入方案名稱的小對話框。</summary>
internal sealed class PresetNameForm : Form
{
    private readonly TextBox _name = new() { Width = 220, MaxLength = 20 };

    private PresetNameForm(string initial)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        Text = "方案名稱";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);
        _name.Text = initial;

        var ok = new Button { Text = "確定", AutoSize = true };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            if (_name.Text.Trim().Length == 0)
            {
                MessageBox.Show(this, "請輸入方案名稱，例如地圖或王的名字。", "方案名稱", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        AcceptButton = ok;
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoSize = true, Anchor = AnchorStyles.Right };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        root.Controls.Add(new Label { Text = "方案名稱（例如地圖或王的名字）", AutoSize = true, Margin = new Padding(3, 3, 3, 6) });
        root.Controls.Add(_name);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    /// <summary>詢問名稱；取消回傳 null。</summary>
    public static string? Ask(IWin32Window owner, string initial)
    {
        using var form = new PresetNameForm(initial);
        return form.ShowDialog(owner) == DialogResult.OK ? form._name.Text.Trim() : null;
    }
}
