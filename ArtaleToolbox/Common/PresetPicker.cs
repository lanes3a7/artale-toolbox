namespace ArtaleToolbox.Common;

/// <summary>有名稱、可複製的方案（生怪倒數的秒數方案、BOSS 技能計時的方案）。</summary>
public interface IPreset<T> where T : IPreset<T>
{
    string Name { get; set; }
    T Clone();
    /// <summary>選單上的摘要，例如「魚屋（25／63 秒）」。</summary>
    string Summary { get; }
}

/// <summary>
/// 設定視窗上方的方案列：「方案 [下拉] [另存新方案…] [刪除]」。
/// <para>
/// 編輯的是方案清單的副本，對話框按「確定」才用 <see cref="Presets"/> 寫回，按「取消」全部不算。
/// 選不同方案時先把欄位記回原本的方案（切回來不會遺失剛改的值），再把新方案帶進欄位。
/// 「另存新方案」用目前欄位的值新增（或覆蓋同名）方案，原本選的方案不受影響。
/// </para>
/// </summary>
public sealed class PresetPicker<T> : FlowLayoutPanel where T : class, IPreset<T>
{
    private readonly ComboBox _box = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Anchor = AnchorStyles.Left };
    private readonly Button _delete = new() { Text = "刪除", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly List<T> _presets;
    private readonly Func<string, T> _create;
    private readonly Action<T> _store;
    private readonly Action<T> _show;
    private readonly Func<bool> _validate;
    private T? _shown;

    /// <param name="presets">目前的方案（會複製一份來編輯）。</param>
    /// <param name="active">目前套用的方案名稱。</param>
    /// <param name="create">用名稱建立空白方案（之後會用 <paramref name="store"/> 填入欄位的值）。</param>
    /// <param name="store">把欄位的值寫進方案。</param>
    /// <param name="show">把方案的值帶進欄位。</param>
    /// <param name="validate">另存前檢查欄位，有問題時自行提示並回傳 false。</param>
    public PresetPicker(IEnumerable<T> presets, string? active, Func<string, T> create, Action<T> store, Action<T> show, Func<bool> validate)
    {
        _presets = presets.Select(p => p.Clone()).ToList();
        _create = create;
        _store = store;
        _show = show;
        _validate = validate;

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Margin = new Padding(0, 0, 0, 8);

        var saveAs = new Button { Text = "另存新方案…", AutoSize = true, Anchor = AnchorStyles.Left };
        saveAs.Click += (_, _) => SaveAs();
        _delete.Click += (_, _) => Delete();
        _box.SelectedIndexChanged += (_, _) => OnSelected();
        Controls.Add(ToolDialog.FieldLabel("方案"));
        Controls.Add(_box);
        Controls.Add(saveAs);
        Controls.Add(_delete);

        Refill(_presets.FirstOrDefault(p => p.Name == active) ?? _presets.FirstOrDefault());
    }

    /// <summary>編輯後的方案清單。</summary>
    public List<T> Presets => _presets;

    /// <summary>選到的方案；按「確定」前先 <see cref="StoreSelected"/> 把欄位寫回。</summary>
    public T? Selected => _box.SelectedItem as T;

    /// <summary>把欄位的值寫回選到的方案並回傳它。</summary>
    public T? StoreSelected()
    {
        if (Selected is { } selected)
            _store(selected);
        return Selected;
    }

    private void Refill(T? select)
    {
        _box.BeginUpdate();
        _box.Items.Clear();
        _box.Items.AddRange(_presets.Cast<object>().ToArray());
        _box.EndUpdate();
        _shown = null;
        if (select is not null)
            _box.SelectedItem = select;
        _delete.Enabled = _presets.Count > 1;
    }

    private void OnSelected()
    {
        if (Selected is not { } preset || ReferenceEquals(preset, _shown))
            return;
        if (_shown is not null)
            _store(_shown);
        _show(preset);
        _shown = preset;
    }

    private void SaveAs()
    {
        if (!_validate())
            return;
        string? name = PresetNameForm.Ask(FindForm()!);
        if (name is null)
            return;
        var existing = _presets.FirstOrDefault(p => p.Name == name);
        if (existing is not null && MessageBox.Show(FindForm(), $"已經有「{name}」方案，要用目前的設定覆蓋嗎？", "另存新方案",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        var preset = existing ?? _create(name);
        _store(preset);
        if (existing is null)
            _presets.Add(preset);
        Refill(preset); // 欄位值已在新方案裡；原本選的方案保持不變
    }

    private void Delete()
    {
        if (Selected is not { } preset || _presets.Count <= 1)
            return;
        if (MessageBox.Show(FindForm(), $"要刪除「{preset.Name}」方案嗎？", "刪除方案", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        int index = _presets.IndexOf(preset);
        _presets.Remove(preset);
        Refill(_presets[Math.Min(index, _presets.Count - 1)]);
    }
}

/// <summary>右鍵選單的「套用方案」子選單：每次展開時依目前的方案重建，點選即套用。</summary>
public static class PresetMenu
{
    public static ToolStripMenuItem Create<T>(Func<IEnumerable<T>> presets, Func<string?> active, Action<T> apply) where T : IPreset<T>
    {
        var menu = new ToolStripMenuItem("套用方案");
        menu.DropDownItems.Add("(無)"); // 佔位，讓子選單箭頭出現
        menu.DropDownOpening += (_, _) =>
        {
            menu.DropDownItems.Clear();
            string? current = active();
            foreach (var preset in presets())
            {
                var p = preset;
                menu.DropDownItems.Add(new ToolStripMenuItem(p.Summary, null, (_, _) => apply(p)) { Checked = p.Name == current });
            }
        };
        return menu;
    }
}

/// <summary>輸入方案名稱的小對話框。</summary>
internal sealed class PresetNameForm : ToolDialog
{
    private readonly TextBox _name = new() { Width = 220, MaxLength = 20 };

    private PresetNameForm() : base("方案名稱")
    {
        StartPosition = FormStartPosition.CenterParent;
        SetContent(
            new Label { Text = "方案名稱（例如地圖或 BOSS 的名字）", AutoSize = true, Margin = new Padding(3, 3, 3, 6) },
            _name);
    }

    protected override bool TryCommit() =>
        _name.Text.Trim().Length > 0 || Warn("請輸入方案名稱，例如地圖或 BOSS 的名字。");

    /// <summary>詢問名稱；取消回傳 null。</summary>
    public static string? Ask(IWin32Window owner)
    {
        using var form = new PresetNameForm();
        return form.ShowDialog(owner) == DialogResult.OK ? form._name.Text.Trim() : null;
    }
}
