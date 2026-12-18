using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.AccCalculator;

namespace ArtaleToolbox.Tools.MageBomb;

/// <summary>
/// 大法炸怪魔攻需求：左邊填魔攻、智力、大招與加成，右邊的怪物表列出 10、20、30 等大招幾下打死各要多少魔攻
/// （和目前魔攻比較上色），以及目前打死的機率；點一隻怪看詳細傷害與 1～3 下打死率。
/// 怪物的名稱、等級、HP、魔防、屬性倍率可以修改或自己新增。
/// </summary>
public sealed class MageBombForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color Muted = Color.FromArgb(150, 115, 80);
    private static readonly Color Bad = Color.FromArgb(180, 40, 30);
    private static readonly Color Reached = Color.FromArgb(255, 240, 120);  // 已達成
    private static readonly Color Near = Color.FromArgb(190, 225, 175);    // 差 50 AP 內
    private static readonly Color Far = Color.FromArgb(246, 205, 205);      // 差得遠
    private const int CloseAp = 50;
    private static readonly int[] ShownLevels = { 10, 20, 30 };

    private readonly MageInputs _inputs = MageInputs.Load();

    private readonly ComboBox _skill = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 8, 3) };
    private readonly NumericUpDown _skillLevel = NewNumber(1, MageMath.MaxSkillLevel);
    private readonly NumericUpDown _matk = NewNumber(1, 9999);
    private readonly NumericUpDown _int = NewNumber(0, 9999);
    private readonly NumericUpDown _charLevel = NewNumber(1, 250);
    private readonly NumericUpDown _mastery = NewNumber(10, 100);
    private readonly CheckBox _crash = NewCheck("魔防消除（傷害 +10%）");
    private readonly CheckBox _amplify = NewCheck("魔力激發（扣完魔防後 ×1.5）");
    private readonly CheckBox _soulSword = NewCheck("魂之劍（傷害 +20%，和魔防消除一起 +30%）");
    private readonly CheckBox _prayer = NewCheck("聖靈祈禱（總傷 + 智力 × 0.025%）");
    private readonly CheckBox _fireBook = NewCheck("火之書（總傷 + 智力 × 0.018%）");
    private readonly NumericUpDown _hits = NewNumber(1, 10);
    private readonly Label _status = new()
    {
        AutoSize = true,
        MaximumSize = new Size(320, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9),
        Margin = new Padding(3, 6, 3, 0),
    };

    private readonly DataGridView _grid = new();
    private readonly ComboBox _pick = new()
    {
        DropDownStyle = ComboBoxStyle.DropDown,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems,
        Width = 200,
        Margin = new Padding(3, 4, 3, 4),
    };
    private readonly Label _detail = new()
    {
        AutoSize = true,
        MaximumSize = new Size(820, 0),
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Margin = new Padding(3, 8, 3, 0),
    };

    private bool _loading; // 程式在填值時不重算

    private const int ColName = 0, ColLevel = 1, ColHp = 2, ColDef = 3, ColElemText = 4, ColElem = 5,
        ColLv10 = 6, ColLv20 = 7, ColLv30 = 8, ColDamage = 9, ColChance = 10;

    public MageBombForm()
    {
        Icon = AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"大法炸怪魔攻需求 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(1260, 830);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(16, 12, 16, 12), BackColor = PageBack };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildInputPanel(), 0, 0);
        root.Controls.Add(BuildResultPanel(), 1, 0);
        Controls.Add(root);

        var header = new WoodHeader("大法炸怪魔攻需求", "大招幾下打死一群怪，要多少魔攻") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        foreach (var (job, skill) in Jobs)
            _skill.Items.Add($"{job}（{MageMath.Name(skill)}）");
        LoadInputs();

        foreach (var c in new[] { _crash, _amplify, _soulSword, _prayer, _fireBook })
            c.CheckedChanged += (_, _) => Recalculate();
        foreach (var n in new[] { _skillLevel, _matk, _int, _charLevel, _mastery, _hits })
        {
            n.ValueChanged += (_, _) => Recalculate();
            n.TextChanged += (_, _) => Recalculate();
        }
        _skill.SelectedIndexChanged += (_, _) => { ShowJobBuffs(); RefreshElements(); Recalculate(); };
        ShowJobBuffs();
        _grid.CellValueChanged += OnCellChanged;
        _grid.RowsRemoved += (_, _) => Recalculate();
        _grid.SelectionChanged += (_, _) => ShowDetail();
        Recalculate();
    }

    // ───────────── 版面 ─────────────

    private Control BuildInputPanel()
    {
        // 沒有表格的面板：整塊一起畫，切換、重算時不閃爍（有表格的面板不能這樣做，捲動會卡）
        var panel = new CreamPanel { Composited = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        void Span(Control c) { grid.Controls.Add(c, 0, row); grid.SetColumnSpan(c, 2); row++; }
        void Pair(string label, Control c) { grid.Controls.Add(NewLabel(label), 0, row); grid.Controls.Add(c, 1, row); row++; }

        Span(NewTitle("大招"));
        Pair("職業", _skill);
        Pair("技能等級", _skillLevel);
        Span(NewTitle("角色", top: 8));
        Pair("魔攻", _matk);
        Pair("智力", _int);
        Pair("角色等級", _charLevel);
        Pair("熟練度 %", _mastery);
        Span(NewHint("魔攻、智力照抄能力值視窗的總值。算需要多少魔攻時，假設之後的 AP 都點智力（魔攻和智力一起加），"
                     + "所以用「魔攻 − 智力」的差距估算智力。熟練度 Artale 大招是 80%。怪物比你高幾級，魔防就多算幾 %。"));
        Span(NewTitle("加成", top: 8));
        Span(_crash);
        Span(_amplify);
        Span(_soulSword);
        Span(_prayer);
        Span(_fireBook);
        Span(NewHint("魔防消除、魂之劍算成扣魔防前的傷害倍率，魔力激發在扣完魔防之後才乘（同原表）；"
                     + "聖靈祈禱、火之書最後乘在總傷上。主教沒有魔力激發。"));
        Span(NewTitle("目標", top: 8));
        Pair("幾下打死", _hits);
        Span(NewHint("表格的「需要魔攻」是最低傷害也能在這幾下內打死（100% 打死）的魔攻。"));
        Span(_status);

        grid.RowCount = row + 1;
        while (grid.RowStyles.Count <= row)
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles[row] = new RowStyle(SizeType.Percent, 100);
        panel.Controls.Add(grid);
        return panel;
    }

    private Control BuildResultPanel()
    {
        var panel = new CreamPanel { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0), Padding = new Padding(14, 10, 14, 12) };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        bar.Controls.Add(NewTitle("怪物"));
        var pickLabel = NewHint("從怪物資料加入：");
        pickLabel.Margin = new Padding(16, 8, 0, 0);
        bar.Controls.Add(pickLabel);
        bar.Controls.Add(_pick);
        var add = new Button { Text = "加入", AutoSize = true, Margin = new Padding(3) };
        var remove = new Button { Text = "移除選取的怪", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
        bar.Controls.Add(add);
        bar.Controls.Add(remove);
        body.Controls.Add(bar);

        var line2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        foreach (var (title, monsters) in Presets)
        {
            var b = new Button { Text = $"帶入{title}", AutoSize = true, Margin = new Padding(3, 2, 8, 2) };
            b.Click += (_, _) => LoadPreset(title, monsters);
            line2.Controls.Add(b);
        }
        var legend = NewHint("需要魔攻：黃＝已達成、綠＝差 50 AP 內、紅＝差得遠。倍率空白會依屬性自動判斷（帶入的怪照原表標記）。");
        legend.Margin = new Padding(6, 7, 3, 4);
        line2.Controls.Add(legend);
        body.Controls.Add(line2);

        SetupGrid();
        body.Controls.Add(_grid);
        body.Controls.Add(_detail);
        body.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(820, 0),
            ForeColor = Muted,
            BackColor = Color.Transparent,
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Margin = new Padding(3, 8, 3, 0),
            Text = "計算方式（同「Artale 大法 1 刀魔攻需求表」）：一下 = ((魔攻² + 魔攻×1000)/300 + 0.5×智力) × 技能攻擊力% × 魔防消除（+10%，主教魂之劍再 +20%）× 屬性 "
                 + "− 魔防×0.5×(1 + 1%×等差)，再 × 魔力激發 × (1 + 智力×聖靈祈禱／火之書%)；最小傷害把魔攻×1000 換成 魔攻×1000×0.9×熟練度。"
                 + "傷害在最小到最大之間平均分布，幾下打死的機率用卷積精確計算。沒有計算命中率。"
                 + "魔防消除當成傷害倍率、魔力激發在扣魔防之後才乘，是原表的假設，還沒實測驗證。",
        });
        panel.Controls.Add(body);

        _pick.Items.AddRange(MonsterDb.All.Select(m => m.Name).Distinct().ToArray<object>());
        add.Click += (_, _) => AddFromDb(_pick.Text.Trim());
        remove.Click += (_, _) => RemoveSelected();
        return panel;
    }

    private void SetupGrid()
    {
        GridDoubleBuffer.Enable(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.Margin = new Padding(3, 6, 3, 0);
        _grid.BackgroundColor = Color.FromArgb(255, 250, 238);
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.AllowUserToResizeRows = false;
        _grid.AllowUserToAddRows = true;
        _grid.AllowUserToDeleteRows = true;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 219, 170);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Gfx.Ink;
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft JhengHei UI", 9, FontStyle.Bold);
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(253, 222, 190);
        _grid.DefaultCellStyle.SelectionForeColor = Gfx.Ink;
        _grid.DefaultCellStyle.ForeColor = Gfx.Ink;
        _grid.GridColor = Color.FromArgb(232, 214, 180);

        void Col(string header, int width, bool editable, bool right = true)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                FillWeight = width,
                MinimumWidth = 40,
                ReadOnly = !editable,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            c.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            if (!editable)
                c.DefaultCellStyle.BackColor = Color.FromArgb(250, 241, 222);
            _grid.Columns.Add(c);
        }
        Col("怪物", 120, true, right: false);
        Col("等級", 46, true);
        Col("HP", 76, true);
        Col("魔防", 52, true);
        Col("屬性", 74, false, right: false);
        Col("倍率", 48, true);
        Col("需要魔攻\nLV10", 66, false);
        Col("需要魔攻\nLV20", 66, false);
        Col("需要魔攻\nLV30", 66, false);
        Col("目前一下傷害", 150, false);
        Col("目前\n打死率", 66, false);

        _grid.CellValidating += (_, e) =>
        {
            if (e.ColumnIndex is not (ColLevel or ColHp or ColDef or ColElem))
                return;
            string text = Convert.ToString(e.FormattedValue)?.Replace(",", "").Trim() ?? "";
            if (text.Length == 0 || (double.TryParse(text, out double v) && v >= 0))
                return;
            e.Cancel = true;
            _status.ForeColor = Bad;
            _status.Text = "等級、HP、魔防、倍率請填 0 以上的數字（倍率空白＝自動）。";
        };
        _grid.DataError += (_, e) => e.ThrowException = false;
    }

    // ───────────── 怪物表 ─────────────

    /// <summary>原表的一隻怪：屬性標記照原表；DbName 是內建怪物資料裡的名稱，顯示的名稱、等級（算等差）、HP、魔防都用內建資料（Name、Hp、MagicDef 是原表的值，對不到資料才用）。</summary>
    internal sealed record PresetMonster(string Name, long Hp, int MagicDef, string Tag, string? DbName);

    /// <summary>
    /// 「帶入」按鈕的怪物清單，照「Artale 大法 1 刀魔攻需求表」的兩個分頁：屬性照原表，名稱、HP、魔防、等級取自內建資料
    /// （對不到的用原表的 HP、魔防，等級填 0＝不算等差）。內建資料的屬性已改成和原表一致。
    /// </summary>
    internal static readonly (string Title, PresetMonster[] Monsters)[] Presets =
    {
        ("神木村＋神殿", new PresetMonster[]
        {
            new("赤翼龍", 53000, 550, "火", "赤翼龍"),
            new("藍翼龍", 57000, 570, "冰", "藍翼龍"),
            new("短刃龍戰士", 56000, 500, "", "短刃龍戰士"),
            new("雙刀龍戰士", 67000, 500, "", "雙刀龍戰士"),
            new("洞穴幼年龍", 68000, 680, "", "洞穴幼年龍"),
            new("幼龍保護者", 80000, 600, "", "幼龍保護者"),
            new("洞穴化石龍", 80000, 700, "死", "化石龍"),
            new("化石龍長老", 85000, 710, "死", "化石龍長老"),
            new("雪女", 78500, 580, "死", "雪女"),
            new("魔精靈", 95000, 500, "死", "魔精靈"),
            new("困拉黑球", 78000, 500, "弱火冰", "困拉黑球"),
            new("悔恨神官", 79000, 800, "冰", "悔恨的神官"),
            new("悔恨守護兵", 90000, 570, "冰", "悔恨的守護兵"),
            new("悔恨守護隊長", 99000, 590, "冰", "悔恨的守護隊長"),
            new("忘卻神官", 123000, 910, "強火", "忘卻的神官"),
            new("忘卻守護兵", 133000, 630, "強火", "忘卻的守護兵"),
            new("忘卻守護隊長", 141000, 680, "強火", "忘卻的守護隊長"),
        }),
        ("新加坡＋幽靈船", new PresetMonster[]
        {
            new("遠古妖精(紫)", 75000, 600, "", "遠古妖精"),
            new("變身垃圾桶", 108000, 600, "", "變身垃圾桶"),
            new("不明飛天物", 110000, 600, "", "不明飛天物"),
            new("禁止標誌", 115000, 600, "", "標示牌"),
            new("測速牌", 120000, 600, "", "限速牌"),
            new("異形滅火器", 125000, 600, "", "異型滅火器"),
            new("藍色大貨車", 131580, 600, "", "藍色大貨車"),
            new("維壯", 173140, 600, "", "維壯"),
            new("史萊奇", 178340, 600, "", "史萊奇"),
            new("蒙特雷瑟", 180930, 600, "", "蒙特雷瑟"),
            new("石化戰士", 183530, 600, "", "石化戰士"),
            new("杜庫", 188730, 600, "", "杜庫"),
            new("幽靈漁夫", 141970, 600, "", "幽靈漁夫"),
            new("幽靈船夫", 144560, 600, "冰", "幽靈船夫"),
            new("幽靈清潔工", 149760, 600, "死", "幽靈清潔工"),
            new("幽靈船員", 152360, 600, "", "幽靈船員"),
        }),
    };

    /// <summary>職業與它的大招：烈焰巫師和火毒一樣用火流星。</summary>
    internal static readonly (string Job, MageSkill Skill)[] Jobs =
    {
        ("冰雷", MageSkill.Blizzard), ("火毒", MageSkill.Meteor), ("烈焰巫師", MageSkill.Meteor), ("主教", MageSkill.Genesis),
    };

    private int CurrentJob => Math.Clamp(_skill.SelectedIndex, 0, Jobs.Length - 1);

    private MageSkill CurrentSkill => Jobs[CurrentJob].Skill;

    /// <param name="tag">原表的屬性標記（火、冰、死、弱火冰、強火、空字串）；null 表示依內建怪物資料判斷。</param>
    private void AddRow(string name, int level, long hp, int magicDef, double? element, string? tag = null)
    {
        int i = _grid.Rows.Add(name, level, hp, magicDef, "", element?.ToString("0.##") ?? "");
        _grid.Rows[i].Cells[ColElem].Tag = element is not null; // true = 自己改過的倍率
        _grid.Rows[i].Cells[ColElemText].Tag = tag;
        FillElement(_grid.Rows[i]);
    }

    private void AddFromDb(string name)
    {
        var m = MonsterDb.All.FirstOrDefault(x => x.Name == name);
        if (m is null)
        {
            _status.ForeColor = Bad;
            _status.Text = $"怪物資料裡沒有「{name}」，可以直接在表格最下面一列自己輸入。";
            return;
        }
        _loading = true;
        AddRow(m.Name, m.Level, m.Hp, m.MagicDef ?? 0, null);
        _loading = false;
        if (m.MagicDef is null)
        {
            _status.ForeColor = Bad;
            _status.Text = $"「{m.Name}」沒有魔防資料，先填 0，請自己修改。";
        }
        _pick.Text = "";
        Recalculate();
    }

    private void LoadPreset(string title, PresetMonster[] monsters)
    {
        _grid.EndEdit();
        if (ReadTargets().Count > 0 && MessageBox.Show(this, $"表格會換成「{title}」的 {monsters.Length} 隻怪，目前的怪會被移除。要繼續嗎？",
                $"帶入{title}", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;
        _loading = true;
        _grid.Rows.Clear();
        AddPreset(monsters);
        _loading = false;
        Recalculate();
    }

    private void AddPreset(PresetMonster[] monsters)
    {
        foreach (var p in monsters)
        {
            var db = p.DbName is null ? null : MonsterDb.All.FirstOrDefault(x => x.Name == p.DbName);
            // 屬性照原表（Artale 改過的克制）；HP、魔防用內建資料（原表新加坡、幽靈船魔防一律暫填 600），沒有資料才用原表的
            AddRow(db?.Name ?? p.Name, db?.Level ?? 0, db?.Hp ?? p.Hp, db?.MagicDef ?? p.MagicDef, null, p.Tag);
        }
    }

    private void RemoveSelected()
    {
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.OwningRow).Where(r => !r.IsNewRow).Distinct().ToList();
        foreach (var r in rows)
            _grid.Rows.Remove(r);
    }

    private void OnCellChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_loading || e.RowIndex < 0)
            return;
        var row = _grid.Rows[e.RowIndex];
        if (e.ColumnIndex == ColElem)
            // 清空＝回到自動判斷；填了數字＝自己指定
            row.Cells[ColElem].Tag = !string.IsNullOrWhiteSpace(Convert.ToString(row.Cells[ColElem].Value));
        if (e.ColumnIndex == ColName)
            row.Cells[ColElemText].Tag = null; // 改了名稱就改用內建怪物資料判斷屬性
        if (e.ColumnIndex is ColName or ColElem)
            FillElement(row);
        if (e.ColumnIndex <= ColElem)
            Recalculate();
    }

    /// <summary>依怪物資料填屬性文字；倍率沒有自己指定時，依目前技能自動填。</summary>
    private void FillElement(DataGridViewRow row)
    {
        bool was = _loading;
        _loading = true;
        string name = Convert.ToString(row.Cells[ColName].Value)?.Trim() ?? "";
        var tag = row.Cells[ColElemText].Tag as string;
        var m = tag is null ? MonsterDb.All.FirstOrDefault(x => x.Name == name) : null;
        row.Cells[ColElemText].Value = tag is not null ? (tag.Length == 0 ? "—" : "表：" + tag) : m is null ? "" : ElementText(m);
        if (row.Cells[ColElem].Tag is not true)
        {
            double rate = tag is not null ? MageMath.SheetElementRate(CurrentSkill, tag)
                : m is null ? 1 : MageMath.ElementRate(CurrentSkill, m.Weak, m.Strong, m.Immune);
            row.Cells[ColElem].Value = rate.ToString("0.##");
            row.Cells[ColElem].Style.ForeColor = Muted; // 灰字＝自動
        }
        else
        {
            row.Cells[ColElem].Style.ForeColor = Gfx.Ink;
        }
        _loading = was;
    }

    private static string ElementText(Monster m)
    {
        var parts = new List<string>();
        if (m.Weak.Any(b => b)) parts.Add("弱" + Monster.Elements(m.Weak).Replace("、", ""));
        if (m.Strong.Any(b => b)) parts.Add("抗" + Monster.Elements(m.Strong).Replace("、", ""));
        if (m.Immune.Any(b => b)) parts.Add("免" + Monster.Elements(m.Immune).Replace("、", ""));
        return parts.Count == 0 ? "—" : string.Join(" ", parts);
    }

    private void RefreshElements()
    {
        foreach (DataGridViewRow r in _grid.Rows)
            if (!r.IsNewRow)
                FillElement(r);
    }

    private sealed record Target(string Name, int Level, long Hp, int MagicDef, double Element);

    private static long Cell(DataGridViewRow r, int col) =>
        long.TryParse(Convert.ToString(r.Cells[col].Value)?.Replace(",", "").Trim(), out long v) ? Math.Max(0, v) : 0;

    private List<(DataGridViewRow Row, Target Target)> ReadTargets()
    {
        var list = new List<(DataGridViewRow, Target)>();
        foreach (DataGridViewRow r in _grid.Rows)
        {
            if (r.IsNewRow)
                continue;
            string name = Convert.ToString(r.Cells[ColName].Value)?.Trim() ?? "";
            long hp = Cell(r, ColHp);
            if (name.Length == 0 || hp <= 0)
                continue;
            double element = double.TryParse(Convert.ToString(r.Cells[ColElem].Value), out double e) ? Math.Max(0, e) : 1;
            list.Add((r, new Target(name, (int)Math.Min(Cell(r, ColLevel), 999), hp, (int)Math.Min(Cell(r, ColDef), 99999), element)));
        }
        return list;
    }

    // ───────────── 計算 ─────────────

    private bool IsBishop => Jobs[CurrentJob].Job == "主教";
    private bool IsFlame => Jobs[CurrentJob].Job == "烈焰巫師";

    /// <summary>依職業顯示能用的加成：主教有魂之劍、聖靈祈禱，沒有魔力激發；烈焰巫師有火之書。</summary>
    private void ShowJobBuffs()
    {
        _amplify.Visible = !IsBishop;
        _soulSword.Visible = _prayer.Visible = IsBishop;
        _fireBook.Visible = IsFlame;
    }

    private bool AmplifyOn => !IsBishop && _amplify.Checked;

    private MageStats StatsAt(int skillLevel)
    {
        double crash = 1 + (_crash.Checked ? 0.1 : 0) + (IsBishop && _soulSword.Checked ? 0.2 : 0);
        double intBonus = IsBishop && _prayer.Checked ? 0.025 / 100 : IsFlame && _fireBook.Checked ? 0.018 / 100 : 0;
        return new((int)Read(_matk), (int)Read(_int), Read(_mastery) / 100, MageMath.SkillAttack(CurrentSkill, skillLevel),
            crash, AmplifyOn ? 1.5 : 1, intBonus);
    }

    private int LevelDiff(Target t) => t.Level - (int)Read(_charLevel);

    private void Recalculate()
    {
        if (_loading)
            return;
        int matk = (int)Read(_matk), gap = matk - (int)Read(_int), hits = (int)Read(_hits), level = (int)Read(_skillLevel);
        var now = StatsAt(level);
        _grid.Columns[ColDamage].HeaderText = $"目前一下傷害\n（{MageMath.Name(CurrentSkill)} LV{level}）";
        _grid.Columns[ColChance].HeaderText = $"目前\n{hits} 下打死率";

        foreach (var (row, t) in ReadTargets())
        {
            for (int k = 0; k < ShownLevels.Length; k++)
            {
                var cell = row.Cells[ColLv10 + k];
                int? need = MageMath.RequiredMatk(StatsAt(ShownLevels[k]), t.Hp, t.MagicDef, LevelDiff(t), t.Element, hits, gap);
                cell.Value = need?.ToString() ?? (t.Element <= 0 ? "免疫" : "—");
                cell.Style.BackColor = need is not int n ? Color.Empty : n <= matk ? Reached : n - matk <= CloseAp ? Near : Far;
            }
            var (min, max) = MageMath.Damage(now, t.MagicDef, LevelDiff(t), t.Element);
            row.Cells[ColDamage].Value = t.Element <= 0 ? "免疫" : $"{min:N0} ~ {max:N0}";
            row.Cells[ColChance].Value = t.Element <= 0 ? "0%" : $"{MageMath.KillChance(min, max, hits, t.Hp) * 100:0.##}%";
        }
        _status.ForeColor = Muted;
        _status.Text = gap < 0 ? "智力比魔攻高，請確認有沒有填反。" : $"魔攻比智力多 {gap}，估算需要魔攻時沿用這個差距。";
        ShowDetail();
    }

    /// <summary>選取的怪：一下的傷害、1～3 下打死率、每秒輸出與 MP。</summary>
    private void ShowDetail()
    {
        if (_loading)
            return;
        var targets = ReadTargets();
        var row = _grid.CurrentCell?.OwningRow;
        var pick = targets.FirstOrDefault(t => t.Row == row);
        if (pick.Target is null)
            pick = targets.FirstOrDefault();
        if (pick.Target is not { } t)
        {
            _detail.Text = "表格裡還沒有怪，可以從上面加入，或按「帶入」。";
            return;
        }
        var s = StatsAt((int)Read(_skillLevel));
        var (min, max) = MageMath.Damage(s, t.MagicDef, LevelDiff(t), t.Element);
        double avg = (min + max) / 2.0;
        string Chance(int n) => $"{MageMath.KillChance(min, max, n, t.Hp) * 100:0.##}%";
        int ms = MageMath.CastMs(CurrentSkill);
        int mp = MageMath.SkillMp(CurrentSkill, (int)Read(_skillLevel)) * (AmplifyOn ? 2 : 1);
        _detail.Text = $"{t.Name}（HP {t.Hp:N0}、魔防 {t.MagicDef}、等差 {Math.Max(0, LevelDiff(t))}、屬性 ×{t.Element:0.##}）\n"
                     + $"一下 {min:N0} ~ {max:N0}，平均 {avg:N0}（血量的 {avg / t.Hp * 100:0.#}%）\n"
                     + $"打死率：1 下 {Chance(1)}　2 下 {Chance(2)}　3 下 {Chance(3)}\n"
                     + $"每 {ms / 1000.0:0.##} 秒一次：每秒輸出 {avg * 1000 / ms:N0}、每分鐘 {avg * 60000 / ms:N0}（單隻）；每次 MP {mp:N0}"
                     + (AmplifyOn ? "（魔力激發加倍）" : "");
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        _loading = true;
        static decimal Clamp(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);
        int job = Array.FindIndex(Jobs, j => j.Job == _inputs.Job);
        if (job < 0)
            job = Math.Max(0, Array.FindIndex(Jobs, j => j.Skill == _inputs.Skill)); // 舊設定只存了技能
        _skill.SelectedIndex = job;
        _skillLevel.Value = Clamp(_skillLevel, _inputs.SkillLevel);
        _matk.Value = Clamp(_matk, _inputs.Matk);
        _int.Value = Clamp(_int, _inputs.Int);
        _charLevel.Value = Clamp(_charLevel, _inputs.CharLevel);
        _mastery.Value = Clamp(_mastery, _inputs.Mastery);
        _crash.Checked = _inputs.UseCrash;
        _amplify.Checked = _inputs.UseAmplify;
        _soulSword.Checked = _inputs.UseSoulSword;
        _prayer.Checked = _inputs.UsePrayer;
        _fireBook.Checked = _inputs.UseFireBook;
        _hits.Value = Clamp(_hits, _inputs.Hits);
        if (_inputs.Monsters.Count == 0)
        {
            AddPreset(Presets[0].Monsters);
        }
        else
        {
            foreach (var m in _inputs.Monsters)
                AddRow(m.Name, m.Level, m.Hp, m.MagicDef, m.Element, m.Tag);
        }
        _loading = false;
    }

    private void SaveInputs()
    {
        _inputs.Job = Jobs[CurrentJob].Job;
        _inputs.Skill = CurrentSkill;
        _inputs.SkillLevel = (int)Read(_skillLevel);
        _inputs.Matk = (int)Read(_matk);
        _inputs.Int = (int)Read(_int);
        _inputs.CharLevel = (int)Read(_charLevel);
        _inputs.Mastery = (int)Read(_mastery);
        _inputs.UseCrash = _crash.Checked;
        _inputs.UseAmplify = _amplify.Checked;
        _inputs.UseSoulSword = _soulSword.Checked;
        _inputs.UsePrayer = _prayer.Checked;
        _inputs.UseFireBook = _fireBook.Checked;
        _inputs.Hits = (int)Read(_hits);
        _inputs.Monsters = ReadTargets().Select(x => new MageInputs.MonsterInput
        {
            Name = x.Target.Name,
            Level = x.Target.Level,
            Hp = x.Target.Hp,
            MagicDef = x.Target.MagicDef,
            Element = x.Row.Cells[ColElem].Tag is true ? x.Target.Element : null,
            Tag = x.Row.Cells[ColElemText].Tag as string,
        }).ToList();
        _inputs.Save();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grid.EndEdit();
        SaveInputs();
        base.OnFormClosing(e);
    }

    // ───────────── 元件 ─────────────

    private static double Read(NumericUpDown n)
    {
        string text = n.Text.Replace(",", "").Trim();
        return (double)(decimal.TryParse(text, out decimal v) ? Math.Clamp(v, n.Minimum, n.Maximum) : n.Value);
    }

    private static CheckBox NewCheck(string text) => new()
    {
        Text = text,
        AutoSize = true,
        BackColor = Color.Transparent,
        Margin = new Padding(3, 3, 3, 1),
    };

    private static NumericUpDown NewNumber(decimal min, decimal max) => new()
    {
        Minimum = min,
        Maximum = max,
        TextAlign = HorizontalAlignment.Right,
        Dock = DockStyle.Fill,
        Margin = new Padding(3, 3, 8, 3),
    };

    private static Label NewLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 5, 6, 5),
    };

    private static Label NewHint(string text) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(300, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 8.5f),
        Margin = new Padding(3, 2, 3, 4),
    };

    private static Label NewTitle(string text, int top = 0) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Brown,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 11, FontStyle.Bold),
        Margin = new Padding(2, top, 2, 6),
    };
}
