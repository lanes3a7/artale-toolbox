using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.BossTimer;

/// <summary>
/// BOSS 技能計時設定：方案、1～10 個倒數器（啟用、名稱、冷卻時間、自動循環、語音、重置鍵）、剩幾秒轉紅。
/// 只列出用到的倒數器，最後一個下面的「新增技能」再多一個、「移除最後一個」拿掉最後一個。
/// <para>
/// 方案包含倒數器的啟用狀態、名稱、時間、自動循環與轉紅秒數；重置鍵不隨方案變，固定對應第 1～10 個倒數器。
/// 方案列見 <see cref="PresetPicker{T}"/>：按「確定」套用選到的方案並把欄位存回這個方案，按「取消」全部不算。
/// </para>
/// </summary>
public sealed class BossSettingsForm : ToolDialog
{
    private sealed class SlotRow
    {
        public readonly CheckBox Enabled = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 6, 0, 3) };
        public readonly TextBox Name = new() { Width = 130, MaxLength = 16, Anchor = AnchorStyles.Left };
        public readonly NumericUpDown Minutes = new BlankAsZeroNumber() { Minimum = 0, Maximum = 1439, Width = 60, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };
        public readonly NumericUpDown Seconds = new BlankAsZeroNumber() { Minimum = 0, Maximum = 59, Width = 50, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };
        public readonly CheckBox Loop = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 6, 6, 3) };
        public readonly CheckBox Voice = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(6, 6, 6, 3) };
        public readonly KeyCaptureButton Key = new() { Width = 120, Height = 28 };
        public readonly Label MinuteUnit = new() { Text = "分", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 4, 3) };
        public readonly Label SecondUnit = new() { Text = "秒", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 10, 3) };

        public Control[] Controls => new Control[] { Enabled, Name, Minutes, MinuteUnit, Seconds, SecondUnit, Loop, Voice, Key };

        public bool Shown
        {
            set { foreach (var c in Controls) c.Visible = value; }
        }

        public int TotalSeconds => (int)Minutes.Value * 60 + (int)Seconds.Value;

        public void SyncEnabled() =>
            Name.Enabled = Minutes.Enabled = Seconds.Enabled = Loop.Enabled = Voice.Enabled = Key.Enabled = Enabled.Checked;
    }

    private readonly BossSettings _settings;
    private readonly PresetPicker<BossPreset> _presets;
    private readonly SlotRow[] _rows = Enumerable.Range(0, BossSettings.MaxSlots).Select(_ => new SlotRow()).ToArray();
    private readonly Button _add = new() { Text = "＋ 新增技能", AutoSize = true, Margin = new Padding(0, 0, 6, 0) };
    private readonly Button _remove = new() { Text = "－ 移除最後一個", AutoSize = true, Margin = Padding.Empty };
    private int _count; // 目前列出的倒數器數量
    private readonly NumericUpDown _warn = new() { Minimum = 0, Maximum = 3600, Width = 70, TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left };

    public BossSettingsForm(BossSettings settings) : base("BOSS 技能計時設定")
    {
        _settings = settings;

        // 倒數器表格：啟用｜名稱｜冷卻時間（分、秒）｜自動循環｜語音｜重置鍵
        var grid = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 9 };
        foreach (var h in new[] { "啟用", "名稱", "冷卻時間", "", "", "", "自動循環", "語音", "重置鍵" })
            grid.Controls.Add(new Label { Text = h, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.DimGray, Margin = new Padding(3, 0, 3, 2) });
        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            row.Key.Key = settings.Keys[i];
            row.Enabled.CheckedChanged += (_, _) => row.SyncEnabled();
            grid.Controls.AddRange(row.Controls);
        }
        // 「新增技能」放在最後一個倒數器下面（隱藏的列不佔空間，所以按鈕一直緊接在最後一個之後）
        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(3, 4, 3, 0) };
        buttons.Controls.Add(_add);
        buttons.Controls.Add(_remove);
        grid.Controls.Add(buttons);
        grid.SetColumnSpan(buttons, 6);
        _add.Click += (_, _) => AddSlot();
        _remove.Click += (_, _) => ShowCount(_count - 1); // 只是不列出，按「取消」就回復

        var warnRow = Row(FieldLabel("剩幾秒轉紅"), _warn, FieldLabel("秒"));
        warnRow.Margin = new Padding(0, 6, 0, 0);

        // 欄位先顯示目前使用中的值，方案列再選中目前的方案
        ShowValues(new BossPreset { Name = settings.ActivePreset ?? "", Slots = settings.Slots, WarnSeconds = settings.WarnSeconds });
        _presets = new PresetPicker<BossPreset>(settings.Presets, settings.ActivePreset,
            name => new BossPreset { Name = name }, StoreValues, ShowValues, () => ValidateRows(checkKeys: false));

        SetContent(_presets, grid, warnRow, HintLabel(
            "每個倒數器對應 BOSS 的一個技能，勾選要用的，浮窗會依啟用的數量調整高度。\n" +
            "按「新增技能」可以再多一個（最多十個），「移除最後一個」拿掉最後一個。\n" +
            "看到 BOSS 放技能時按重置鍵，從冷卻時間重新倒數；勾「自動循環」的倒數器時間到會自動重來，\n" +
            "適合固定間隔施放的技能。" + KeyCaptureButton.Hint + "\n" +
            "勾「語音」的倒數器轉紅時會唸出「X秒後＋名稱」（例如「30秒後技能 1」），使用 Windows 內建的中文語音；轉紅秒數設 0 時不會唸。\n" +
            "名稱裡括號中的內容不會唸出來（半形、全形括號都可以），可以拿來寫備註，例如「黑鎖(先躲)」只唸「黑鎖」。\n" +
            "方案會記住倒數器的啟用、名稱、時間、自動循環、語音與轉紅秒數；重置鍵固定，不隨方案改變。"));
    }

    /// <summary>列出前 count 個倒數器，其餘隱藏；滿 10 個時「新增技能」變灰。</summary>
    private void ShowCount(int count)
    {
        _count = Math.Clamp(count, 1, _rows.Length);
        for (int i = 0; i < _rows.Length; i++)
            _rows[i].Shown = i < _count;
        _add.Enabled = _count < _rows.Length;
        _remove.Enabled = _count > 1;
    }

    private void AddSlot()
    {
        if (_count >= _rows.Length)
            return;
        var row = _rows[_count];
        var slot = BossSettings.DefaultSlot(_count);
        row.Name.Text = slot.Name;
        row.Minutes.Value = slot.Seconds / 60;
        row.Seconds.Value = slot.Seconds % 60;
        row.Loop.Checked = row.Voice.Checked = false;
        row.Enabled.Checked = true; // 新增就是要用，直接啟用
        row.SyncEnabled();
        ShowCount(_count + 1);
        row.Name.Focus();
        row.Name.SelectAll();
    }

    private void ShowValues(BossPreset p)
    {
        ShowCount(p.Slots.Count);
        for (int i = 0; i < _rows.Length; i++)
        {
            var slot = i < p.Slots.Count ? p.Slots[i] : BossSettings.DefaultSlot(i);
            var row = _rows[i];
            row.Enabled.Checked = slot.Enabled;
            row.Loop.Checked = slot.Loop;
            row.Voice.Checked = slot.Voice;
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
        p.Slots = _rows.Take(_count).Select((row, i) => new BossSlot
        {
            Enabled = row.Enabled.Checked,
            Loop = row.Loop.Checked,
            Voice = row.Voice.Checked,
            Name = row.Name.Text.Trim() is { Length: > 0 } name ? name : $"技能 {i + 1}",
            Seconds = Math.Max(1, row.TotalSeconds),
        }).ToList();
        p.WarnSeconds = (int)_warn.Value;
    }

    /// <summary>檢查啟用中的倒數器；有問題時顯示訊息並回傳 false。</summary>
    private bool ValidateRows(bool checkKeys)
    {
        var enabled = _rows.Take(_count).Select((row, i) => (row, i)).Where(x => x.row.Enabled.Checked).ToList();
        foreach (var (row, i) in enabled)
            if (row.TotalSeconds <= 0)
                return Warn($"第 {i + 1} 個倒數器「{row.Name.Text.Trim()}」的時間不能是 0。");
        if (checkKeys && enabled.GroupBy(x => x.row.Key.Key).FirstOrDefault(g => g.Count() > 1) is { } dup)
            return Warn($"{string.Join("、", dup.Select(x => $"第 {x.i + 1} 個"))}倒數器的重置鍵都是 {KeyNames.Format(dup.Key)}，\n請設定不同的按鍵。");
        return true;
    }

    protected override bool TryCommit()
    {
        if (!ValidateRows(checkKeys: true) || _presets.StoreSelected() is not { } selected)
            return false;
        _settings.Presets = _presets.Presets;
        _settings.Keys = _rows.Select(r => r.Key.Key).ToList();
        _settings.ApplyPreset(selected); // 套用並存檔
        return true;
    }
}
