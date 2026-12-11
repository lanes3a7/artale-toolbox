using GameToolbox.Common;
using GameToolbox.Tools.RespawnTimer;

namespace GameToolbox.Tools.BossTimer;

/// <summary>
/// BOSS 技能計時設定：方案、五個倒數器（啟用、名稱、冷卻時間、自動循環、重置鍵）、剩幾秒轉紅。
/// <para>
/// 方案包含倒數器的啟用狀態、名稱、時間、自動循環與轉紅秒數；重置鍵不隨方案變，固定對應第 1～5 個倒數器。
/// 選方案會把該方案帶進欄位；按「確定」套用選到的方案並把欄位存回這個方案；「另存新方案」用目前欄位新增方案。
/// 方案的新增、刪除、修改都要按「確定」才會生效，按「取消」全部不算。
/// </para>
/// </summary>
public sealed class BossSettingsForm : Form
{
    private sealed class SlotRow
    {
        public readonly CheckBox Enabled = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 6, 0, 3) };
        public readonly TextBox Name = new() { Width = 130, MaxLength = 16, Anchor = AnchorStyles.Left };
        public readonly NumericUpDown Minutes = new() { Minimum = 0, Maximum = 1439, Width = 60, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };
        public readonly NumericUpDown Seconds = new() { Minimum = 0, Maximum = 59, Width = 50, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };
        public readonly CheckBox Loop = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 6, 6, 3) };
        public readonly Button Key = new() { Width = 120, Height = 28, Anchor = AnchorStyles.Left };
        public Keys KeyValue;

        public int TotalSeconds => (int)Minutes.Value * 60 + (int)Seconds.Value;

        public void SyncEnabled()
        {
            Name.Enabled = Minutes.Enabled = Seconds.Enabled = Loop.Enabled = Key.Enabled = Enabled.Checked;
        }
    }

    private readonly BossSettings _settings;
    private readonly List<BossPreset> _presets; // 編輯中的副本，按「確定」才寫回
    private readonly SlotRow[] _rows = Enumerable.Range(0, BossSettings.MaxSlots).Select(_ => new SlotRow()).ToArray();
    private readonly ComboBox _presetBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Anchor = AnchorStyles.Left };
    private readonly Button _deleteButton = new() { Text = "刪除", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly NumericUpDown _warn = new() { Minimum = 0, Maximum = 3600, Width = 70, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };
    private BossPreset? _shown;      // 欄位目前顯示的方案
    private SlotRow? _capturing;     // 正在等待新按鍵的列

    public BossSettingsForm(BossSettings settings)
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        _settings = settings;
        _presets = settings.Presets.Select(p => p.Clone()).ToList();

        Text = "BOSS 技能計時設定";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);

        // 方案列
        var saveAs = new Button { Text = "另存新方案…", AutoSize = true, Anchor = AnchorStyles.Left };
        saveAs.Click += (_, _) => SaveAsNewPreset();
        _deleteButton.Click += (_, _) => DeletePreset();
        _presetBox.SelectedIndexChanged += (_, _) => OnPresetSelected();
        var presetRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        presetRow.Controls.Add(Label("方案", new Padding(3, 8, 8, 3)));
        presetRow.Controls.Add(_presetBox);
        presetRow.Controls.Add(saveAs);
        presetRow.Controls.Add(_deleteButton);

        // 倒數器表格：啟用｜名稱｜時間（分、秒）｜重置鍵
        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 8 };
        foreach (var h in new[] { "啟用", "名稱", "冷卻時間", "", "", "", "自動循環", "重置鍵" })
            grid.Controls.Add(Header(h));
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            row.KeyValue = settings.Keys[i];
            row.Enabled.CheckedChanged += (_, _) => { row.SyncEnabled(); if (_capturing is { Key.Enabled: false }) CancelCapture(); };
            row.Key.Click += (_, _) => { _capturing = row; RefreshKeyText(); };
            grid.Controls.Add(row.Enabled);
            grid.Controls.Add(row.Name);
            grid.Controls.Add(row.Minutes);
            grid.Controls.Add(Label("分", new Padding(0, 8, 4, 3)));
            grid.Controls.Add(row.Seconds);
            grid.Controls.Add(Label("秒", new Padding(0, 8, 10, 3)));
            grid.Controls.Add(row.Loop);
            grid.Controls.Add(row.Key);
        }

        var warnRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
        warnRow.Controls.Add(Label("剩幾秒轉紅", new Padding(3, 8, 8, 3)));
        warnRow.Controls.Add(_warn);
        warnRow.Controls.Add(Label("秒", new Padding(0, 8, 3, 3)));

        var hint = new Label
        {
            Text = "每個倒數器對應 BOSS 的一個技能，勾選要用的（最多五個），浮窗會依啟用的數量調整高度。\n" +
                   "看到 BOSS 放技能時按重置鍵，從冷卻時間重新倒數；勾「自動循環」的倒數器時間到會自動重來，\n" +
                   "適合固定間隔施放的技能。點重置鍵欄位後按下新按鍵，可搭配 Ctrl / Shift / Alt，Esc 取消。\n" +
                   "方案會記住倒數器的啟用、名稱、時間、自動循環與轉紅秒數；重置鍵固定，不隨方案改變。",
            AutoSize = true,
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
        root.Controls.Add(presetRow);
        root.Controls.Add(grid);
        root.Controls.Add(warnRow);
        root.Controls.Add(hint);
        root.Controls.Add(buttons);
        Controls.Add(root);

        // 欄位先顯示目前使用中的值，再選中目前的方案
        ShowValues(new BossPreset { Name = settings.ActivePreset ?? "", Slots = settings.Slots, WarnSeconds = settings.WarnSeconds });
        RefreshKeyText();
        RefreshPresetBox(_presets.FirstOrDefault(p => p.Name == settings.ActivePreset) ?? _presets.FirstOrDefault());
    }

    private static Label Label(string text, Padding margin) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = margin };

    private static Label Header(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.DimGray, Margin = new Padding(3, 0, 3, 2) };

    // ───────────── 按鍵擷取 ─────────────

    /// <summary>擷取中時攔下所有按鍵（含 Tab、Enter），避免被對話框拿去切換焦點或按下按鈕。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturing is null)
            return base.ProcessCmdKey(ref msg, keyData);
        Keys code = keyData & Keys.KeyCode;
        if (KeyNames.IsModifier(code))
            return true;
        if (code != Keys.Escape)
            _capturing.KeyValue = keyData;
        CancelCapture();
        return true;
    }

    private void CancelCapture()
    {
        _capturing = null;
        RefreshKeyText();
    }

    private void RefreshKeyText()
    {
        foreach (var row in _rows)
            row.Key.Text = row == _capturing ? "請按鍵…" : KeyNames.Format(row.KeyValue);
    }

    // ───────────── 方案 ─────────────

    private void RefreshPresetBox(BossPreset? select)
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

    /// <summary>換方案前，先把欄位記回原本顯示的方案，切回來時不會遺失剛改的值。</summary>
    private void OnPresetSelected()
    {
        if (_presetBox.SelectedItem is not BossPreset preset || ReferenceEquals(preset, _shown))
            return;
        if (_shown is not null)
            StoreValues(_shown);
        ShowValues(preset);
        _shown = preset;
    }

    private void ShowValues(BossPreset p)
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            var slot = i < p.Slots.Count ? p.Slots[i] : BossSettings.DefaultSlot(i);
            var row = _rows[i];
            row.Enabled.Checked = slot.Enabled;
            row.Loop.Checked = slot.Loop;
            row.Name.Text = slot.Name;
            int sec = Math.Clamp(slot.Seconds, 1, BossSettings.MaxSeconds);
            row.Minutes.Value = sec / 60;
            row.Seconds.Value = sec % 60;
            row.SyncEnabled();
        }
        _warn.Value = Math.Clamp(p.WarnSeconds, 0, 3600);
    }

    private void StoreValues(BossPreset p)
    {
        p.Slots = _rows.Select((row, i) => new BossSlot
        {
            Enabled = row.Enabled.Checked,
            Loop = row.Loop.Checked,
            Name = row.Name.Text.Trim() is { Length: > 0 } name ? name : $"技能 {i + 1}",
            Seconds = Math.Max(1, row.TotalSeconds),
        }).ToList();
        p.WarnSeconds = (int)_warn.Value;
    }

    /// <summary>檢查啟用中的倒數器；有問題時顯示訊息並回傳 false。</summary>
    private bool ValidateRows(bool checkKeys)
    {
        string? problem = null;
        var enabled = _rows.Select((row, i) => (row, i)).Where(x => x.row.Enabled.Checked).ToList();
        foreach (var (row, i) in enabled)
        {
            if (row.TotalSeconds <= 0)
            {
                problem = $"第 {i + 1} 個倒數器「{row.Name.Text.Trim()}」的時間不能是 0。";
                break;
            }
        }
        if (problem is null && checkKeys)
        {
            var dup = enabled.GroupBy(x => x.row.KeyValue).FirstOrDefault(g => g.Count() > 1);
            if (dup is not null)
                problem = $"{string.Join("、", dup.Select(x => $"第 {x.i + 1} 個"))}倒數器的重置鍵都是 {KeyNames.Format(dup.Key)}，\n請設定不同的按鍵。";
        }
        if (problem is null)
            return true;
        MessageBox.Show(this, problem, "BOSS 技能計時設定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private void SaveAsNewPreset()
    {
        if (!ValidateRows(checkKeys: false))
            return;
        string? name = PresetNameForm.Ask(this, "");
        if (name is null)
            return;

        var existing = _presets.FirstOrDefault(p => p.Name == name);
        if (existing is not null && MessageBox.Show(this, $"已經有「{name}」方案，要用目前的設定覆蓋嗎？", "另存新方案",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        // 原本選的方案保持不變：欄位只存進新方案
        var preset = existing ?? new BossPreset { Name = name };
        StoreValues(preset);
        if (existing is null)
            _presets.Add(preset);
        RefreshPresetBox(preset);
    }

    private void DeletePreset()
    {
        if (_presetBox.SelectedItem is not BossPreset preset || _presets.Count <= 1)
            return;
        if (MessageBox.Show(this, $"要刪除「{preset.Name}」方案嗎？", "刪除方案", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        int index = _presets.IndexOf(preset);
        _presets.Remove(preset);
        _shown = null;
        RefreshPresetBox(_presets[Math.Min(index, _presets.Count - 1)]);
    }

    private void OnOk(object? sender, EventArgs e)
    {
        if (!ValidateRows(checkKeys: true) || _presetBox.SelectedItem is not BossPreset selected)
            return;

        StoreValues(selected);
        _settings.Presets = _presets;
        _settings.Keys = _rows.Select(r => r.KeyValue).ToList();
        _settings.ApplyPreset(selected); // 套用並存檔

        DialogResult = DialogResult.OK;
        Close();
    }
}
