using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.AccCalculator;

namespace ArtaleToolbox.Tools.Leveling;

/// <summary>
/// 有效輸出經驗比較：輸入表攻、暴擊與技能（預設一招，按「新增技能比較」再加第二招），
/// 比較打各種怪物時每次攻擊的經驗，列出換怪門檻與防禦消除的增傷。
/// 怪物表的前四欄（名稱、HP、EXP、物防）可以編輯或新增，後面是計算結果。
/// </summary>
public sealed class LevelingForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color Muted = Color.FromArgb(150, 115, 80);
    private static readonly Color Accent = Color.FromArgb(200, 85, 15);
    private static readonly Color Bad = Color.FromArgb(180, 40, 30);
    private const int SimTrials = 6000;
    private static readonly DataGridViewCellStyle BestCell = new()
    {
        ForeColor = Accent,
        Font = new Font("Microsoft JhengHei UI", 10, FontStyle.Bold),
    };

    private readonly LevelingInputs _inputs = LevelingInputs.Load();

    // 表攻
    private readonly NumericUpDown _min = NewNumber(0, 999999);
    private readonly NumericUpDown _max = NewNumber(0, 999999);
    private readonly NumericUpDown _charLevel = NewNumber(1, AccMath.MaxCharLevel);
    private readonly NumericUpDown _accuracy = NewNumber(0, 9999);
    private readonly NumericUpDown _critRate = NewNumber(0, 100);
    private readonly NumericUpDown _critDamage = NewNumber(0, 9999);
    private readonly SkillFields _skill1 = new();
    private readonly SkillFields _skill2 = new();
    private readonly List<Control> _skill2Controls = new(); // 技能 2 的整段欄位，不比較時隱藏
    private readonly Button _compare = new() { AutoSize = true, Margin = new Padding(3, 8, 3, 2) };
    private bool Comparing => _inputs.CompareSkills;
    private readonly CheckBox _defenseBreak = new()
    {
        Text = "防禦消除（怪物防禦 −20%）",
        AutoSize = true,
        BackColor = Color.Transparent,
        Margin = new Padding(3, 8, 3, 4),
    };
    private readonly Button _go = new()
    {
        Text = "計算",
        Height = 40,
        Dock = DockStyle.Fill,
        Font = new Font("Microsoft JhengHei UI", 11, FontStyle.Bold),
        Margin = new Padding(3, 8, 3, 2),
    };
    private readonly Label _status = new()
    {
        AutoSize = true,
        MaximumSize = new Size(320, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9),
        Margin = new Padding(3, 2, 3, 0),
    };

    // 結果
    private readonly VerdictCard _verdict1 = new() { Composited = true };
    private readonly VerdictCard _verdict2 = new() { Composited = true };
    private readonly DataGridView _grid = new();
    private readonly ComboBox _pick = new()
    {
        DropDownStyle = ComboBoxStyle.DropDown,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems,
        Width = 200,
        Margin = new Padding(3, 4, 3, 4),
    };
    private readonly Label _thresholds = new()
    {
        AutoSize = true,
        MaximumSize = new Size(800, 0),
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Margin = new Padding(3, 6, 3, 0),
    };

    private CancellationTokenSource? _running;

    // 表格欄位
    private const int ColName = 0, ColHp = 1, ColExp = 2, ColDef = 3, ColLevel = 4, ColAvoid = 5, ColHit = 6, ColCut = 7,
        ColS1Hits = 8, ColS1Exp = 9, ColS2Hits = 10, ColS2Exp = 11, ColS1Break = 12, ColS2Break = 13;

    public LevelingForm()
    {
        Icon = AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"有效輸出經驗比較 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(1260, 870);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(16, 12, 16, 12),
            BackColor = PageBack,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildInputPanel(), 0, 0);
        root.Controls.Add(BuildResultPanel(), 1, 0);
        Controls.Add(root);

        var header = new WoodHeader("有效輸出經驗比較", "打哪隻怪每次攻擊拿到的經驗最多，也可以比較兩招技能") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        LoadInputs();

        foreach (var n in new[] { _min, _max, _charLevel, _accuracy, _critRate, _critDamage }.Concat(_skill1.Numbers).Concat(_skill2.Numbers))
        {
            n.ValueChanged += (_, _) => MarkDirty();
            n.TextChanged += (_, _) => MarkDirty();
        }
        _skill1.Name.TextChanged += (_, _) => { UpdateSkillNames(); MarkDirty(); };
        _skill2.Name.TextChanged += (_, _) => { UpdateSkillNames(); MarkDirty(); };
        _defenseBreak.CheckedChanged += (_, _) => MarkDirty();
        _grid.CellValueChanged += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex <= ColAvoid) MarkDirty(); };
        _grid.RowsRemoved += (_, _) => MarkDirty();
        _go.Click += (_, _) => Run();
        _compare.Click += (_, _) => { _inputs.CompareSkills = !_inputs.CompareSkills; ApplyCompare(); MarkDirty(); Run(); };
        AcceptButton = _go;

        UpdateSkillNames();
        ApplyCompare();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Run();
    }

    // ───────────── 版面 ─────────────

    private Control BuildInputPanel()
    {
        // 沒有表格的面板：整塊一起畫，切換、重算時不閃爍（有表格的面板不能這樣做，捲動會卡）
        var panel = new CreamPanel { Composited = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        int row = 0;
        Span(grid, ref row, NewTitle("表攻"));
        Pair(grid, ref row, "最小", _min, "最大", _max);
        Span(grid, ref row, NewHint("照抄能力值視窗上的表攻，例如 360 ~ 642 就填 360 和 642。"));

        Span(grid, ref row, NewTitle("命中", top: 8));
        Pair(grid, ref row, "等級", _charLevel, "命中", _accuracy);
        Span(grid, ref row, NewHint("命中照抄能力值視窗；怪物的等級與迴避在右邊表格，用來算命中率。"));

        Span(grid, ref row, NewTitle("暴擊", top: 8));
        Pair(grid, ref row, "爆率 %", _critRate, "爆傷 %", _critDamage);

        foreach (var (title, s) in new[] { ("技能 1", _skill1), ("技能 2", _skill2) })
        {
            int before = grid.Controls.Count;
            Span(grid, ref row, NewTitle(title, top: 8));
            Pair(grid, ref row, "名稱", s.Name, null, null);
            Pair(grid, ref row, "每段 %", s.Percent, "段數", s.Lines);
            Pair(grid, ref row, "打到幾隻", s.Targets, null, null);
            if (s == _skill2)
                _skill2Controls.AddRange(grid.Controls.Cast<Control>().Skip(before));
        }
        Span(grid, ref row, _compare);
        Span(grid, ref row, NewHint("「打到幾隻」填平均每次實際打到的數量，可以有小數，例如 3.5。"));

        Span(grid, ref row, NewTitle("戰鬥條件", top: 8));
        Span(grid, ref row, _defenseBreak);
        Span(grid, ref row, _go);
        Span(grid, ref row, _status);
        grid.RowCount = row + 1;
        while (grid.RowStyles.Count <= row)
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles[row] = new RowStyle(SizeType.Percent, 100);

        panel.Controls.Add(grid);
        return panel;
    }

    private Control BuildResultPanel()
    {
        var column = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = PageBack, Margin = new Padding(8, 0, 0, 0) };
        column.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        column.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var verdicts = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, BackColor = PageBack, Margin = new Padding(0, 0, 0, 8) };
        verdicts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        verdicts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _verdict1.Margin = new Padding(0, 0, 6, 0);
        _verdict2.Margin = new Padding(6, 0, 0, 0);
        verdicts.Controls.Add(_verdict1, 0, 0);
        verdicts.Controls.Add(_verdict2, 1, 0);
        column.Controls.Add(verdicts, 0, 0);

        var panel = new CreamPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 12) };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        bar.Controls.Add(NewTitle("比較的怪物"));
        var pickLabel = NewHint("從怪物資料加入：");
        pickLabel.Margin = new Padding(16, 8, 0, 0);
        bar.Controls.Add(pickLabel);
        bar.Controls.Add(_pick);
        var add = new Button { Text = "加入", AutoSize = true, Margin = new Padding(3, 3, 3, 3) };
        var remove = new Button { Text = "移除選取的怪", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
        var preset = new Button { Text = "帶入常見練等怪", AutoSize = true, Margin = new Padding(3, 2, 8, 2) };
        bar.Controls.Add(add);
        bar.Controls.Add(remove);
        body.Controls.Add(bar);
        // 第二行：常見練等怪按鈕 + 說明（放同一行會把表格撐得比面板寬）
        var line2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        var hint = NewHint("名稱、HP、EXP、物防可以直接修改，也可以在最下面一列自己輸入新的怪。");
        hint.Margin = new Padding(3, 7, 3, 4);
        line2.Controls.Add(preset);
        line2.Controls.Add(hint);
        body.Controls.Add(line2);

        SetupGrid();
        body.Controls.Add(_grid);
        body.Controls.Add(_thresholds);
        body.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(800, 0),
            ForeColor = Muted,
            BackColor = Color.Transparent,
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Margin = new Padding(3, 8, 3, 0),
            Text = "計算方式：每段在表攻區間內隨機抽基礎傷害、各自判定暴擊（暴擊倍率 = 每段% + 爆傷%），"
                 + $"再扣掉 物防 × {LevelingMath.DefenseRate}（捨去小數），扣完最少 1。"
                 + "防禦扣法是 Artale 實測推出的（表攻整段往下平移），係數還在驗證中。"
                 + "命中率用命中率計算機的公式（等級差與迴避），打不中的攻擊不算傷害，平均幾次會除以命中率。"
                 + "每次 EXP = 怪物 EXP ÷ 平均幾次 × 打到幾隻，假設兩招攻速相同、怪夠多不用等重生；結果用模擬算出，門檻附近會有一點誤差。"
                 + "防禦消除增傷是用公式直接算每段平均傷害多了多少。",
        });
        panel.Controls.Add(body);
        column.Controls.Add(panel, 0, 1);

        _pick.Items.AddRange(MonsterDb.All.Select(m => m.Name).Distinct().ToArray<object>());
        add.Click += (_, _) => AddFromDb();
        remove.Click += (_, _) => RemoveSelected();
        preset.Click += (_, _) => LoadPreset();
        return column;
    }

    private void SetupGrid()
    {
        GridDoubleBuffer.Enable(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.Margin = new Padding(3, 6, 3, 0);
        _grid.BackgroundColor = Color.FromArgb(255, 250, 238);
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; // 欄寬依比例填滿，不用左右捲動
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
        Col("怪物", 112, true, right: false);
        Col("HP", 78, true);
        Col("EXP", 62, true);
        Col("物防", 50, true);
        Col("等級", 44, true);
        Col("迴避", 44, true);
        Col("命中率", 54, false);
        Col("每段扣", 50, false);
        Col("技能1\n平均幾次", 66, false);
        Col("技能1\n每次 EXP", 70, false);
        Col("技能2\n平均幾次", 66, false);
        Col("技能2\n每次 EXP", 70, false);
        Col("防禦消除\n技能1增傷", 72, false);
        Col("防禦消除\n技能2增傷", 72, false);

        _grid.CellValidating += (_, e) =>
        {
            if (e.ColumnIndex is not (ColHp or ColExp or ColDef or ColLevel or ColAvoid))
                return;
            string text = Convert.ToString(e.FormattedValue)?.Replace(",", "").Trim() ?? "";
            if (text.Length == 0 || (long.TryParse(text, out long v) && v >= 0))
                return;
            e.Cancel = true;
            _status.ForeColor = Bad;
            _status.Text = "HP、EXP、物防、等級、迴避請填 0 以上的整數。";
        };
        _grid.DataError += (_, e) => e.ThrowException = false;
    }

    private static void Span(TableLayoutPanel grid, ref int row, Control c)
    {
        grid.Controls.Add(c, 0, row);
        grid.SetColumnSpan(c, 4);
        row++;
    }

    private static void Pair(TableLayoutPanel grid, ref int row, string l1, Control c1, string? l2, Control? c2)
    {
        grid.Controls.Add(NewLabel(l1), 0, row);
        grid.Controls.Add(c1, 1, row);
        if (l2 is not null && c2 is not null)
        {
            grid.Controls.Add(NewLabel(l2), 2, row);
            grid.Controls.Add(c2, 3, row);
        }
        else
        {
            grid.SetColumnSpan(c1, 3);
        }
        row++;
    }

    // ───────────── 怪物表 ─────────────

    private void AddFromDb()
    {
        string name = _pick.Text.Trim();
        var m = MonsterDb.All.FirstOrDefault(x => x.Name == name);
        if (m is null)
        {
            _status.ForeColor = Bad;
            _status.Text = $"怪物資料裡沒有「{name}」，可以直接在表格最下面一列自己輸入。";
            return;
        }
        _grid.Rows.Add(m.Name, m.Hp, m.Exp, m.PhysDef ?? 0, m.Level, m.Avoid);
        if (m.PhysDef is null)
        {
            _status.ForeColor = Bad;
            _status.Text = $"「{m.Name}」沒有物防資料，先填 0，請自己修改。";
        }
        _pick.Text = "";
    }

    /// <summary>「帶入常見練等怪」的清單（名稱以內建怪物資料為準，數值也從資料帶入）。</summary>
    internal static readonly string[] PresetMonsters =
        { "菇菇寶貝", "青蛙", "黑肥肥", "火肥肥", "沙漠毒蠍", "鋼鐵穆太", "洛伊德", "魔龍", "刺鰭魚" };

    /// <summary>把表格換成常見練等怪；表格裡有清單外的怪時先確認，免得自己輸入的怪被清掉。</summary>
    private void LoadPreset()
    {
        _grid.EndEdit();
        var custom = ReadTargets().Select(t => t.Target.Name).Where(n => !PresetMonsters.Contains(n)).ToList();
        if (custom.Count > 0 && MessageBox.Show(this,
                $"表格會換成 {PresetMonsters.Length} 隻常見練等怪，目前的「{string.Join("、", custom.Take(5))}{(custom.Count > 5 ? "…" : "")}」會被移除。要繼續嗎？",
                "帶入常見練等怪", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        _grid.Rows.Clear();
        foreach (var name in PresetMonsters)
        {
            var m = MonsterDb.All.FirstOrDefault(x => x.Name == name);
            if (m is not null)
                _grid.Rows.Add(m.Name, m.Hp, m.Exp, m.PhysDef ?? 0, m.Level, m.Avoid);
        }
        Run();
    }

    private void RemoveSelected()
    {
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.OwningRow)
            .Where(r => !r.IsNewRow).Distinct().ToList();
        foreach (var r in rows)
            _grid.Rows.Remove(r);
    }

    /// <summary>表格裡填好的怪（名稱不空、HP &gt; 0）。</summary>
    private List<(DataGridViewRow Row, Target Target)> ReadTargets()
    {
        var list = new List<(DataGridViewRow, Target)>();
        foreach (DataGridViewRow r in _grid.Rows)
        {
            if (r.IsNewRow)
                continue;
            string name = Convert.ToString(r.Cells[ColName].Value)?.Trim() ?? "";
            long hp = Cell(r, ColHp), exp = Cell(r, ColExp), def = Cell(r, ColDef);
            int level = (int)Math.Min(Cell(r, ColLevel), 999), avoid = (int)Math.Min(Cell(r, ColAvoid), 99999);
            if (name.Length == 0 || hp <= 0)
                continue;
            list.Add((r, new Target(name, hp, exp, (int)Math.Min(def, int.MaxValue), level, avoid, HitRate(level, avoid))));
        }
        return list;
    }

    /// <summary>角色對這隻怪的物理命中率（0–1），公式同命中率計算機。</summary>
    private double HitRate(int monLevel, int monAvoid) =>
        AccMath.Compute(AttackType.Physical, (int)Read(_charLevel), (int)Read(_accuracy), 0, monLevel, monAvoid).Rate / 100;

    private static long Cell(DataGridViewRow r, int col) =>
        long.TryParse(Convert.ToString(r.Cells[col].Value)?.Replace(",", "").Trim(), out long v) ? Math.Max(0, v) : 0;

    // ───────────── 計算 ─────────────

    private Stats ReadStats() => new(Read(_min), Read(_max), Read(_critRate) / 100.0, Read(_critDamage) / 100.0);

    private void UpdateSkillNames()
    {
        string n1 = SkillName(_skill1, 1), n2 = SkillName(_skill2, 2);
        _grid.Columns[ColS1Hits].HeaderText = $"{n1}\n平均幾次";
        _grid.Columns[ColS1Exp].HeaderText = $"{n1}\n每次 EXP";
        _grid.Columns[ColS2Hits].HeaderText = $"{n2}\n平均幾次";
        _grid.Columns[ColS2Exp].HeaderText = $"{n2}\n每次 EXP";
        _grid.Columns[ColS1Break].HeaderText = $"防禦消除\n{n1}增傷";
        _grid.Columns[ColS2Break].HeaderText = $"防禦消除\n{n2}增傷";
    }

    private static string SkillName(SkillFields f, int n) => f.Name.Text.Trim() is { Length: > 0 } s ? s : $"技能{n}";

    /// <summary>依是否比較兩招，顯示或隱藏技能 2 的欄位、表格欄與第二張結論卡。</summary>
    private void ApplyCompare()
    {
        bool on = Comparing;
        SuspendLayout();
        foreach (var c in _skill2Controls)
            c.Visible = on;
        _compare.Text = on ? "－ 取消技能比較" : "＋ 新增技能比較";
        foreach (int col in new[] { ColS2Hits, ColS2Exp, ColS2Break })
            _grid.Columns[col].Visible = on;
        _verdict2.Visible = on;
        if (_verdict1.Parent is TableLayoutPanel verdicts)
        {
            verdicts.SetColumnSpan(_verdict1, on ? 1 : 2);
            _verdict1.Margin = new Padding(0, 0, on ? 6 : 0, 0);
        }
        ResumeLayout(true);
    }

    private Skill ReadSkill(SkillFields f, int n) =>
        new(SkillName(f, n), Read(f.Percent) / 100.0, (int)Read(f.Lines), Read(f.Targets));

    private void MarkDirty()
    {
        _status.ForeColor = Muted;
        _status.Text = "數值已修改，按「計算」更新。";
    }

    private async void Run()
    {
        _grid.EndEdit();
        var stats = ReadStats();
        var s1 = ReadSkill(_skill1, 1);
        bool compare = Comparing;
        var s2 = compare ? ReadSkill(_skill2, 2) : s1; // 不比較時只算技能 1
        string? error = Validate(stats, s1, s2);
        var targets = ReadTargets();
        if (error is null && targets.Count == 0)
            error = "請至少放一隻怪（名稱與 HP 要填）。";
        if (error is not null)
        {
            _status.ForeColor = Bad;
            _status.Text = error;
            return;
        }

        _running?.Cancel();
        var cts = _running = new CancellationTokenSource();
        bool brk = _defenseBreak.Checked;
        var list = targets.Select(t => t.Target).ToList();
        _status.ForeColor = Muted;
        _status.Text = "計算中…";
        _thresholds.Text = "";

        try
        {
            var results = await Task.Run(() => list.AsParallel().AsOrdered().Select(t =>
            {
                var rng = new Random();
                var a = LevelingMath.Simulate(t, s1, stats, brk, SimTrials, rng);
                return (A: a, B: compare ? LevelingMath.Simulate(t, s2, stats, brk, SimTrials, rng) : a);
            }).ToList(), cts.Token);
            if (cts.IsCancellationRequested)
                return;
            ShowResults(targets, results, stats, s1, s2, brk, compare);

            _thresholds.Text = "正在算換怪門檻…";
            // 表攻從目前的 30% 掃到 300%（最小與最大等比例變動）
            double lo = Math.Max(10, stats.Max * 0.3), hi = Math.Max(lo + 10, stats.Max * 3);
            var only1 = await Task.Run(() => LevelingMath.Thresholds(list, s1, s2, stats, brk, false, lo, hi, cancel: cts.Token), cts.Token);
            var both = compare ? await Task.Run(() => LevelingMath.Thresholds(list, s1, s2, stats, brk, true, lo, hi, cancel: cts.Token), cts.Token) : null;
            if (cts.IsCancellationRequested)
                return;
            string Range(int max) => $"{Math.Round(stats.ScaledTo(max).Min):0} ~ {max}";
            string Lines(IReadOnlyList<(int Max, int From, int To)> c) => c.Count == 0
                ? $"　表攻 {Range((int)lo)} 到 {Range((int)hi)} 之間，最好的怪都不會變"
                : string.Join("\n", c.Select(x => $"　表攻約 {Range(x.Max)}：{list[x.From].Name} → {list[x.To].Name}"));
            _thresholds.Text = "換怪門檻（表攻最小、最大等比例提高或降低時）\n"
                + (both is null
                    ? $"{s1.Name}：\n{Lines(only1)}"
                    : $"只用{s1.Name}：\n{Lines(only1)}\n兩招都能用（{s2.Name}打到 {s2.Targets:0.#} 隻）：\n{Lines(both)}");
            _status.Text = "已更新" + (brk ? "（含防禦消除）" : "") + "。";
            SaveInputs();
        }
        catch (OperationCanceledException)
        {
            // 又按了一次計算，舊的結果不用了
        }
    }

    private static string? Validate(Stats s, Skill s1, Skill s2)
    {
        if (s.Max <= 0)
            return "表攻最大要大於 0。";
        if (s.Min > s.Max)
            return "表攻最小不能大於最大。";
        foreach (var (k, i) in new[] { (s1, 1), (s2, 2) }.Distinct())
        {
            if (k.Percent <= 0)
                return $"技能 {i} 的每段 % 要大於 0。";
            if (k.Lines is < 1 or > 30)
                return $"技能 {i} 的段數請填 1 到 30。";
            if (k.Targets is < 1 or > 30)
                return $"技能 {i} 的打到幾隻請填 1 到 30。";
        }
        return null;
    }

    private void ShowResults(List<(DataGridViewRow Row, Target Target)> targets, List<(KillResult A, KillResult B)> results,
        Stats stats, Skill s1, Skill s2, bool brk, bool compare)
    {
        static string Hits(Target t, KillResult r) => t.HitRate <= 0 ? "打不中" : r.CanKill ? r.Attacks.ToString("0.00") : "打不動";
        string Boost(Skill k, Target t)
        {
            double a = LevelingMath.ExpectedHit(stats, k, LevelingMath.Reduction(t.PhysDef));
            double b = LevelingMath.ExpectedHit(stats, k, LevelingMath.Reduction(t.PhysDef * LevelingMath.DefenseBreak));
            if (a <= 1)
                return b > 1 ? "原本打不動" : "都打不動";
            return $"+{(b / a - 1) * 100:0.0}%";
        }

        int best1 = Enumerable.Range(0, results.Count).MaxBy(i => results[i].A.ExpPerAttack);
        int bestAll = Enumerable.Range(0, results.Count).MaxBy(i => Math.Max(results[i].A.ExpPerAttack, results[i].B.ExpPerAttack));
        bool win2 = compare && results[bestAll].B.ExpPerAttack > results[bestAll].A.ExpPerAttack;

        foreach (DataGridViewRow r in _grid.Rows)
            for (int c = ColCut; c <= ColS2Break; c++)
                if (!r.IsNewRow)
                {
                    r.Cells[c].Value = "";
                    r.Cells[c].Style = new DataGridViewCellStyle();
                }
        for (int i = 0; i < targets.Count; i++)
        {
            var (row, t) = targets[i];
            var (a, b) = results[i];
            row.Cells[ColHit].Value = $"{Math.Floor(t.HitRate * 1000) / 10:0.#}%";
            if (t.HitRate < 1)
                row.Cells[ColHit].Style = new DataGridViewCellStyle { ForeColor = Bad };
            row.Cells[ColCut].Value = LevelingMath.Reduction(t, brk);
            row.Cells[ColS1Hits].Value = Hits(t, a);
            row.Cells[ColS1Exp].Value = a.ExpPerAttack.ToString("0.0");
            row.Cells[ColS2Hits].Value = Hits(t, b);
            row.Cells[ColS2Exp].Value = b.ExpPerAttack.ToString("0.0");
            row.Cells[ColS1Break].Value = Boost(s1, t);
            row.Cells[ColS2Break].Value = Boost(s2, t);
        }
        targets[best1].Row.Cells[ColS1Exp].Style = BestCell;
        if (win2)
            targets[bestAll].Row.Cells[ColS2Exp].Style = BestCell;

        _verdict1.SetText(compare ? $"只用{s1.Name}" : $"用{s1.Name}最好打的怪", targets[best1].Target.Name, $"每次攻擊 {results[best1].A.ExpPerAttack:0.0} EXP");
        var bestAllExp = Math.Max(results[bestAll].A.ExpPerAttack, results[bestAll].B.ExpPerAttack);
        _verdict2.SetText("兩招都能用", targets[bestAll].Target.Name, $"{(win2 ? s2.Name : s1.Name)}，每次攻擊 {bestAllExp:0.0} EXP");
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        static decimal Clamp(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);
        _min.Value = Clamp(_min, _inputs.MinDamage);
        _charLevel.Value = Clamp(_charLevel, _inputs.CharLevel);
        _accuracy.Value = Clamp(_accuracy, _inputs.Accuracy);
        _max.Value = Clamp(_max, _inputs.MaxDamage);
        _critRate.Value = Clamp(_critRate, _inputs.CritRate);
        _critDamage.Value = Clamp(_critDamage, _inputs.CritDamage);
        _skill1.Load(_inputs.Skill1);
        _skill2.Load(_inputs.Skill2);
        _defenseBreak.Checked = _inputs.DefenseBreak;
        foreach (var m in _inputs.Monsters)
        {
            // v5.2 以前存的怪沒有等級與迴避：名稱在怪物資料裡就補上
            if (m.Level == 0 && m.Avoid == 0 && MonsterDb.All.FirstOrDefault(x => x.Name == m.Name) is { } db)
                (m.Level, m.Avoid) = (db.Level, db.Avoid);
            _grid.Rows.Add(m.Name, m.Hp, m.Exp, m.PhysDef, m.Level, m.Avoid);
        }
        _status.Text = "";
    }

    private void SaveInputs()
    {
        _inputs.MinDamage = (int)Read(_min);
        _inputs.CharLevel = (int)Read(_charLevel);
        _inputs.Accuracy = (int)Read(_accuracy);
        _inputs.MaxDamage = (int)Read(_max);
        _inputs.CritRate = (int)Read(_critRate);
        _inputs.CritDamage = (int)Read(_critDamage);
        _inputs.Skill1 = _skill1.ToInput();
        _inputs.Skill2 = _skill2.ToInput();
        _inputs.DefenseBreak = _defenseBreak.Checked;
        _inputs.Monsters = ReadTargets().Select(t => new LevelingInputs.MonsterInput
        {
            Name = t.Target.Name,
            Hp = t.Target.Hp,
            Exp = t.Target.Exp,
            PhysDef = t.Target.PhysDef,
            Level = t.Target.Level,
            Avoid = t.Target.Avoid,
        }).ToList();
        _inputs.Save();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _running?.Cancel();
        _grid.EndEdit();
        SaveInputs();
        base.OnFormClosing(e);
    }

    // ───────────── 元件 ─────────────

    /// <summary>讀取欄位目前的值；正在輸入時以畫面上的文字為準。</summary>
    private static double Read(NumericUpDown n)
    {
        string text = n.Text.Replace(",", "").Trim();
        return (double)(decimal.TryParse(text, out decimal v) ? Math.Clamp(v, n.Minimum, n.Maximum) : n.Value);
    }

    private static NumericUpDown NewNumber(decimal min, decimal max, int decimals = 0, decimal step = 1) => new()
    {
        Minimum = min,
        Maximum = max,
        DecimalPlaces = decimals,
        Increment = step,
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
        MaximumSize = new Size(800, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9),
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

    /// <summary>一招技能的輸入欄位。</summary>
    private sealed class SkillFields
    {
        public readonly TextBox Name = new() { MaxLength = 12, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 8, 3) };
        public readonly NumericUpDown Percent = NewNumber(1, 9999);
        public readonly NumericUpDown Lines = NewNumber(1, 30);
        public readonly NumericUpDown Targets = NewNumber(1, 30, 1, 0.5m);

        public IEnumerable<NumericUpDown> Numbers => new[] { Percent, Lines, Targets };

        public void Load(LevelingInputs.SkillInput s)
        {
            Name.Text = s.Name;
            Percent.Value = Math.Clamp(s.Percent, Percent.Minimum, Percent.Maximum);
            Lines.Value = Math.Clamp(s.Lines, Lines.Minimum, Lines.Maximum);
            Targets.Value = Math.Clamp(s.Targets, Targets.Minimum, Targets.Maximum);
        }

        public LevelingInputs.SkillInput ToInput() => new()
        {
            Name = Name.Text.Trim(),
            Percent = (decimal)Read(Percent),
            Lines = (int)Read(Lines),
            Targets = (decimal)Read(Targets),
        };
    }

    /// <summary>上方的結論卡：標題、最佳怪物、說明。</summary>
    private sealed class VerdictCard : CreamPanel
    {
        private readonly Label _title = new() { AutoSize = true, ForeColor = Muted, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 9.5f) };
        private readonly Label _main = new() { AutoSize = true, ForeColor = Accent, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 18, FontStyle.Bold) };
        private readonly Label _detail = new() { AutoSize = true, ForeColor = Gfx.Ink, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 9.5f) };

        public VerdictCard()
        {
            Dock = DockStyle.Fill;
            Height = 96;
            Padding = new Padding(16, 10, 16, 10);
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
            flow.Controls.AddRange(new Control[] { _title, _main, _detail });
            Controls.Add(flow);
            SetText("—", "—", "");
        }

        public void SetText(string title, string main, string detail)
        {
            _title.Text = title;
            _main.Text = main;
            _detail.Text = detail;
        }
    }
}
