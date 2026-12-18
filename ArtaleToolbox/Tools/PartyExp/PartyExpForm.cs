using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.AccCalculator;

namespace ArtaleToolbox.Tools.PartyExp;

/// <summary>
/// 吸趴經驗分配：左邊選怪（經驗、等級），右邊的隊伍表填每個人的等級與經驗加倍，
/// 算出每個人打一隻怪分到的白字、黃字與總經驗。預設帶練者加一個隊員，可以新增、移除隊員（最多 6 人）。
/// </summary>
public sealed class PartyExpForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color Muted = Color.FromArgb(150, 115, 80);
    private static readonly Color Bad = Color.FromArgb(180, 40, 30);
    private static readonly Color Gain = Color.FromArgb(200, 90, 20);
    private const int MaxMembers = 6;
    private const int ScrollRate = 100, HotTimeRate = 200;
    private static readonly (string Text, int Rate)[] Prayers = { ("無", 0), ("死7 +25%", 25), ("活7 +50%", 50) };

    private readonly PartyExpInputs _inputs = PartyExpInputs.Load();

    private readonly ComboBox _pick = new()
    {
        DropDownStyle = ComboBoxStyle.DropDown,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems,
        Dock = DockStyle.Fill,
        Margin = new Padding(3, 3, 8, 3),
    };
    private readonly NumericUpDown _exp = NewNumber(0, 99_999_999);
    private readonly NumericUpDown _monsterLevel = NewNumber(0, 250);
    private readonly Label _status = new()
    {
        AutoSize = true,
        MaximumSize = new Size(270, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9),
        Margin = new Padding(3, 6, 3, 0),
    };

    private readonly DataGridView _grid = new();
    private readonly Button _add = new() { Text = "＋ 新增隊員", AutoSize = true, Margin = new Padding(16, 3, 3, 3) };
    private readonly Button _remove = new() { Text = "－ 移除選取的隊員", AutoSize = true, Margin = new Padding(8, 3, 3, 3) };
    private readonly Label _summary = new()
    {
        AutoSize = true,
        MaximumSize = new Size(820, 0),
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Margin = new Padding(3, 8, 3, 0),
    };

    private bool _loading; // 程式在填值時不重算

    private const int ColName = 0, ColLevel = 1, ColEvent = 2, ColScroll = 3, ColHot = 4, ColPrayer = 5,
        ColShare = 6, ColWhite = 7, ColYellow = 8, ColTotal = 9, ColRatio = 10;

    public PartyExpForm()
    {
        Icon = AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"吸趴經驗分配 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(1200, 600);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(16, 12, 16, 12), BackColor = PageBack };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 310));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildInputPanel(), 0, 0);
        root.Controls.Add(BuildPartyPanel(), 1, 0);
        Controls.Add(root);

        var header = new WoodHeader("吸趴經驗分配", "帶練時每個人打一隻怪分到多少經驗") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        LoadInputs();
        foreach (var n in new[] { _exp, _monsterLevel })
        {
            n.ValueChanged += (_, _) => Recalculate();
            n.TextChanged += (_, _) => Recalculate();
        }
        _pick.SelectionChangeCommitted += (_, _) => BeginInvoke((Action)PickMonster); // 等下拉選單把文字換好再讀
        _pick.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            e.SuppressKeyPress = true;
            PickMonster();
        };
        _grid.CellValueChanged += (_, e) =>
        {
            if (!_loading && e.RowIndex >= 0 && e.ColumnIndex <= ColPrayer)
                Recalculate();
        };
        // 勾選、下拉選單改了馬上生效，不用等離開格子
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty && _grid.CurrentCell?.ColumnIndex is ColScroll or ColHot or ColPrayer)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _add.Click += (_, _) => AddMember();
        _remove.Click += (_, _) => RemoveSelected();
        Recalculate();
    }

    // ───────────── 版面 ─────────────

    private Control BuildInputPanel()
    {
        // 沒有表格的面板：整塊一起畫，重算時不閃爍
        var panel = new CreamPanel { Composited = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        void Span(Control c) { grid.Controls.Add(c, 0, row); grid.SetColumnSpan(c, 2); row++; }
        void Pair(string label, Control c) { grid.Controls.Add(NewLabel(label), 0, row); grid.Controls.Add(c, 1, row); row++; }

        Span(NewTitle("怪物"));
        Pair("選怪", _pick);
        Pair("怪物經驗", _exp);
        Pair("怪物等級", _monsterLevel);
        Span(NewHint("從怪物資料選怪會帶入經驗和等級，也可以自己填。等級 ≥ 怪物等級 − 5 的人才分得到經驗；怪物等級填 0 表示每個人都算。"));
        Span(NewTitle("加倍項目", top: 8));
        Span(NewHint($"每個人各自填：活動經驗加倍 %（每次活動的區間、倍率不同，自己填）、經驗加倍卷（藍卷 +{ScrollRate}%）、"
                     + $"hot time（+{HotTimeRate}%）、祈禱（死7 +25%、活7 +50%）。加倍是相加的。"));
        Span(_status);

        grid.RowCount = row + 1;
        while (grid.RowStyles.Count <= row)
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles[row] = new RowStyle(SizeType.Percent, 100);
        panel.Controls.Add(grid);

        _pick.Items.AddRange(MonsterDb.All.Select(m => m.Name).Distinct().ToArray<object>());
        return panel;
    }

    private Control BuildPartyPanel()
    {
        var panel = new CreamPanel { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0), Padding = new Padding(14, 10, 14, 12) };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        bar.Controls.Add(NewTitle("隊伍"));
        bar.Controls.Add(_add);
        bar.Controls.Add(_remove);
        var tip = NewHint("第一列是帶練者（打怪的人），不能移除。");
        tip.MaximumSize = new Size(400, 0);
        tip.Margin = new Padding(12, 9, 3, 0);
        bar.Controls.Add(tip);
        body.Controls.Add(bar);

        SetupGrid();
        body.Controls.Add(_grid);
        body.Controls.Add(_summary);
        body.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(820, 0),
            ForeColor = Muted,
            BackColor = Color.Transparent,
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Margin = new Padding(3, 8, 3, 0),
            Text = "計算方式（同「光哥 artale 工具」的吸趴表）：帶練者白字 = 20% × 怪物經驗 + 80% × 怪物經驗 × 自己等級 ÷ 有效隊員等級總和 × (1 + 加倍)；"
                 + "其他隊員白字 = 80% × 怪物經驗 × 自己等級 ÷ 等級總和 × (1 + 加倍)；只有一個人分經驗時白字 = 怪物經驗 × (1 + 加倍)。"
                 + "黃字（組隊經驗）= 白字 × (有效人數 − 1) × 10%。每一步都捨去小數。"
                 + "和原表不同：原表多人時帶練者沒算活動加倍、一個人時祈禱固定 25%，這裡每個人都照自己填的加倍算。",
        });
        panel.Controls.Add(body);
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
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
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
        _grid.RowTemplate.Height = 30;

        void Add(DataGridViewColumn c, string header, int width, bool editable, bool right = true)
        {
            c.HeaderText = header;
            c.FillWeight = width;
            c.MinimumWidth = 40;
            c.ReadOnly = !editable;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            if (!editable)
                c.DefaultCellStyle.BackColor = Color.FromArgb(250, 241, 222);
            _grid.Columns.Add(c);
        }
        Add(new DataGridViewTextBoxColumn(), "名稱", 80, true, right: false);
        Add(new DataGridViewTextBoxColumn(), "等級", 50, true);
        Add(new DataGridViewTextBoxColumn(), "活動加倍 %", 62, true);
        Add(new DataGridViewCheckBoxColumn(), $"藍卷\n+{ScrollRate}%", 50, true);
        Add(new DataGridViewCheckBoxColumn(), $"hot time\n+{HotTimeRate}%", 56, true);
        var prayer = new DataGridViewComboBoxColumn { DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton, FlatStyle = FlatStyle.Flat };
        prayer.Items.AddRange(Prayers.Select(p => p.Text).ToArray<object>());
        Add(prayer, "祈禱", 100, true, right: false);
        Add(new DataGridViewTextBoxColumn(), "分經驗", 60, false, right: false);
        Add(new DataGridViewTextBoxColumn(), "白字", 66, false);
        Add(new DataGridViewTextBoxColumn(), "黃字\n（組隊）", 66, false);
        Add(new DataGridViewTextBoxColumn(), "總經驗", 70, false);
        Add(new DataGridViewTextBoxColumn(), "相較\n怪物經驗", 66, false);
        _grid.Columns[ColScroll].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns[ColHot].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns[ColTotal].DefaultCellStyle.Font = new Font("Microsoft JhengHei UI", 10, FontStyle.Bold);

        _grid.CellValidating += (_, e) =>
        {
            if (e.ColumnIndex is not (ColLevel or ColEvent))
                return;
            string text = Convert.ToString(e.FormattedValue)?.Replace(",", "").Replace("%", "").Trim() ?? "";
            if (text.Length == 0 || (int.TryParse(text, out int v) && v >= 0 && v <= 9999))
                return;
            e.Cancel = true;
            _status.ForeColor = Bad;
            _status.Text = "等級、活動加倍 % 請填 0 以上的整數（空白＝0）。";
        };
        _grid.DataError += (_, e) => e.ThrowException = false;
    }

    // ───────────── 隊伍 ─────────────

    private void AddRow(PartyExpInputs.Member m)
    {
        string prayer = Prayers.FirstOrDefault(p => p.Rate == m.Prayer).Text ?? Prayers[0].Text;
        _grid.Rows.Add(m.Name, m.Level > 0 ? m.Level : "", m.Event > 0 ? m.Event : "", m.Scroll, m.HotTime, prayer);
    }

    private void AddMember()
    {
        _grid.EndEdit();
        if (_grid.Rows.Count >= MaxMembers)
        {
            _status.ForeColor = Bad;
            _status.Text = $"一個隊伍最多 {MaxMembers} 人。";
            return;
        }
        // 新隊員沿用上一個隊員的加倍項目，通常大家一樣
        var last = ReadMembers().LastOrDefault();
        _loading = true;
        AddRow(new PartyExpInputs.Member
        {
            Name = NextName(),
            Event = last?.Event ?? 0,
            Scroll = last?.Scroll ?? false,
            HotTime = last?.HotTime ?? false,
            Prayer = last?.Prayer ?? 0,
        });
        _loading = false;
        int row = _grid.Rows.Count - 1;
        _grid.CurrentCell = _grid.Rows[row].Cells[ColLevel];
        Recalculate();
    }

    private string NextName()
    {
        var names = ReadMembers().Select(m => m.Name).ToHashSet();
        for (int i = 1; ; i++)
            if (!names.Contains($"隊員{i}"))
                return $"隊員{i}";
    }

    private void RemoveSelected()
    {
        _grid.EndEdit();
        var rows = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.OwningRow).Where(r => r.Index > 0).Distinct().ToList();
        if (rows.Count == 0)
        {
            _status.ForeColor = Bad;
            _status.Text = "先點要移除的隊員（帶練者不能移除）。";
            return;
        }
        foreach (var r in rows)
            _grid.Rows.Remove(r);
        Recalculate();
    }

    private static int CellInt(DataGridViewRow r, int col) =>
        int.TryParse(Convert.ToString(r.Cells[col].Value)?.Replace(",", "").Replace("%", "").Trim(), out int v) ? Math.Max(0, v) : 0;

    private List<PartyExpInputs.Member> ReadMembers() => _grid.Rows.Cast<DataGridViewRow>().Select(r => new PartyExpInputs.Member
    {
        Name = Convert.ToString(r.Cells[ColName].Value)?.Trim() ?? "",
        Level = CellInt(r, ColLevel),
        Event = CellInt(r, ColEvent),
        Scroll = r.Cells[ColScroll].Value is true,
        HotTime = r.Cells[ColHot].Value is true,
        Prayer = Prayers.FirstOrDefault(p => p.Text == Convert.ToString(r.Cells[ColPrayer].Value)).Rate,
    }).ToList();

    private static double BonusOf(PartyExpInputs.Member m) =>
        (m.Event + (m.Scroll ? ScrollRate : 0) + (m.HotTime ? HotTimeRate : 0) + m.Prayer) / 100.0;

    // ───────────── 怪物 ─────────────

    private void PickMonster()
    {
        string name = _pick.Text.Trim();
        if (name.Length == 0)
            return;
        var m = MonsterDb.All.FirstOrDefault(x => x.Name == name);
        if (m is null)
        {
            _status.ForeColor = Bad;
            _status.Text = $"怪物資料裡沒有「{name}」，可以直接填經驗和等級。";
            return;
        }
        _loading = true;
        _exp.Value = Math.Clamp(m.Exp, _exp.Minimum, _exp.Maximum);
        _monsterLevel.Value = Math.Clamp(m.Level, _monsterLevel.Minimum, _monsterLevel.Maximum);
        _loading = false;
        Recalculate();
    }

    // ───────────── 計算 ─────────────

    private void Recalculate()
    {
        if (_loading)
            return;
        _status.ForeColor = Muted;
        _status.Text = "";
        long exp = (long)Read(_exp);
        int monsterLevel = (int)Read(_monsterLevel);
        var members = ReadMembers();
        var shares = members.Select(m => new PartyShare(m.Level, BonusOf(m), PartyExpMath.IsEffective(m.Level, monsterLevel))).ToList();
        var split = PartyExpMath.Split(exp, shares);
        int n = shares.Count(s => s.Effective);

        _loading = true;
        for (int i = 0; i < members.Count; i++)
        {
            var row = _grid.Rows[i];
            var (white, yellow) = split[i];
            bool on = shares[i].Effective;
            row.Cells[ColShare].Value = on ? "✔" : members[i].Level <= 0 ? "沒填等級" : "等級太低";
            row.Cells[ColShare].Style.ForeColor = on ? Gfx.Ink : Bad;
            row.Cells[ColWhite].Value = on ? white.ToString("N0") : "—";
            row.Cells[ColYellow].Value = on ? yellow.ToString("N0") : "—";
            row.Cells[ColTotal].Value = on ? (white + yellow).ToString("N0") : "—";
            row.Cells[ColRatio].Value = on && exp > 0 ? $"{(white + yellow) * 100.0 / exp:0.0}%" : "—";
            row.Cells[ColTotal].Style.ForeColor = on ? Gain : Muted;
        }
        _loading = false;

        long sumWhite = split.Sum(s => s.White), sumYellow = split.Sum(s => s.Yellow);
        _summary.Text = n == 0
            ? "沒有人分得到經驗：請填等級（等級 ≥ 怪物等級 − 5 才分得到）。"
            : $"有效 {n} 人，組隊經驗 +{(n - 1) * 10}%。全隊合計：白字 {sumWhite:N0} ＋ 黃字 {sumYellow:N0} ＝ {sumWhite + sumYellow:N0}"
              + (exp > 0 ? $"（怪物經驗的 {(sumWhite + sumYellow) * 100.0 / exp:0.0}%）" : "");
        _add.Enabled = members.Count < MaxMembers;
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        _loading = true;
        _pick.Text = _inputs.MonsterName;
        _exp.Value = Math.Clamp(_inputs.MonsterExp, _exp.Minimum, _exp.Maximum);
        _monsterLevel.Value = Math.Clamp(_inputs.MonsterLevel, _monsterLevel.Minimum, _monsterLevel.Maximum);
        var members = _inputs.Members.Count > 0 ? _inputs.Members : new PartyExpInputs().Members;
        foreach (var m in members.Take(MaxMembers))
            AddRow(m);
        _loading = false;
    }

    private void SaveInputs()
    {
        _inputs.MonsterName = _pick.Text.Trim();
        _inputs.MonsterExp = (long)Read(_exp);
        _inputs.MonsterLevel = (int)Read(_monsterLevel);
        _inputs.Members = ReadMembers();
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

    private static NumericUpDown NewNumber(decimal min, decimal max) => new BlankAsZeroNumber
    {
        Minimum = min,
        Maximum = max,
        ThousandsSeparator = true,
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
        MaximumSize = new Size(270, 0),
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
