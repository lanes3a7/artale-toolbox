using GameToolbox.Common;
using GameToolbox.Common.GameScan;
using GameToolbox.Platform;

namespace GameToolbox.Tools.AccCalculator;

/// <summary>命中率計算機：左邊選怪物（或自行輸入怪物等級、閃避），右邊輸入角色數值，即時顯示命中率。</summary>
public sealed class AccCalculatorForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color Muted = Color.FromArgb(150, 115, 80);

    private readonly AccInputs _inputs = AccInputs.Load();

    // 怪物
    private readonly TextBox _search = new() { PlaceholderText = "搜尋名稱或等級…" };
    private readonly ListBox _monsters = new() { IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle };
    private readonly NumericUpDown _monLevel = NewNumber(1, 250);
    private readonly NumericUpDown _monAvoid = NewNumber(0, 999);
    private readonly Label _hp = NewValue();
    private readonly Label _exp = NewValue();
    private readonly Label _mp = NewValue();
    private readonly Label _def = NewValue();
    private readonly Label _weak = NewValue();
    private readonly Label _strong = NewValue();
    private readonly Label _immune = NewValue();
    private readonly Button _dropsButton = new()
    {
        Text = "掉落物與出沒地圖",
        AutoSize = true,
        Enabled = false,
        Margin = new Padding(3, 8, 3, 0),
    };

    // 角色
    private readonly NumericUpDown _charLevel = NewNumber(1, 200);
    private readonly RadioButton _physical = new() { Text = "物理", AutoSize = true, BackColor = Color.Transparent };
    private readonly RadioButton _magical = new() { Text = "魔法", AutoSize = true, BackColor = Color.Transparent };
    private readonly Label _mainStatLabel = NewLabel("命中");
    private readonly NumericUpDown _mainStat = NewNumber(0, 9999);
    private readonly Label _lukLabel = NewLabel("幸運");
    private readonly NumericUpDown _luk = NewNumber(0, 9999);
    private readonly Label _magicHint = new()
    {
        Text = "魔法命中 = 智力 ÷ 10 + 幸運 ÷ 10（各自無條件捨去）",
        AutoSize = true,
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 8.5f),
        Margin = new Padding(3, 0, 3, 4),
    };

    // 結果
    private readonly AccGauge _gauge = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 4) };
    private readonly Label _acc1 = NewValue();
    private readonly Label _acc100 = NewValue();
    private readonly Label _current = NewValue();
    private readonly Label _sameAccLevel = NewProjection();
    private readonly Label _allPointsLevel = NewProjection();
    private readonly Label _shortfall = new()
    {
        AutoSize = true,
        ForeColor = Color.FromArgb(190, 80, 0),
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold),
        Margin = new Padding(3, 6, 3, 0),
    };

    // 從遊戲畫面辨識數值
    private readonly GameScanBar _scanBar = new(
        "在遊戲中打開角色資料視窗（物理需展開「詳細說明」看命中率），選好攻擊類型後按「擷取並辨識」。", 600)
    { Dock = DockStyle.Fill };

    private bool _updating; // 程式在填欄位時不重算、不清掉怪物選取

    public AccCalculatorForm()
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"命中率計算機 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(660, 810);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(16, 12, 16, 8),
            BackColor = PageBack,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_scanBar, 0, 0);
        root.SetColumnSpan(_scanBar, 2);
        root.Controls.Add(BuildMonsterPanel(), 0, 1);
        root.Controls.Add(BuildCharacterPanel(), 1, 1);
        var credit = new Label
        {
            Text = "怪物數值以 boa19950303 Artale 命中率表為準，公式與其餘怪物參考 Maple-ACC-calculator（a2983456456，原作 MrSoupman），實際以遊戲內為準。",
            AutoSize = true,
            MaximumSize = new Size(620, 0),
            ForeColor = Muted,
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Margin = new Padding(4, 6, 4, 0),
        };
        root.Controls.Add(credit, 0, 2);
        root.SetColumnSpan(credit, 2);
        Controls.Add(root);

        var header = new WoodHeader("命中率計算機", "選擇怪物、輸入角色數值，算出實際命中率") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        LoadInputs();
        _scanBar.Fields = () => FieldsFor(CurrentType);
        _scanBar.Apply = ApplyScan;

        _search.TextChanged += (_, _) => FilterMonsters();
        _monsters.SelectedIndexChanged += (_, _) => OnMonsterSelected();
        _dropsButton.Click += (_, _) =>
        {
            if (_monsters.SelectedItem is not Monster m)
                return;
            using var form = new MonsterDropsForm(m);
            form.ShowDialog(this);
        };
        foreach (var n in new[] { _monLevel, _monAvoid })
        {
            n.ValueChanged += (_, _) => OnMonsterStatsEdited();
            n.TextChanged += (_, _) => OnMonsterStatsEdited();
        }
        foreach (var n in new[] { _charLevel, _mainStat, _luk })
        {
            n.ValueChanged += (_, _) => Recalculate();
            n.TextChanged += (_, _) => Recalculate();
        }
        _physical.CheckedChanged += (_, _) =>
        {
            // 顯示／隱藏幸運欄位會重排版面，等全部改完再一次排
            SuspendLayout();
            UpdateAttackType();
            Recalculate();
            ResumeLayout(true);
        };
        Recalculate();
    }

    // ───────────── 版面 ─────────────

    private Control BuildMonsterPanel()
    {
        var panel = new CreamPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        AddSpan(grid, ref row, NewTitle("怪物"));
        AddSpan(grid, ref row, _search);
        _search.Dock = DockStyle.Fill;
        SetRowStyle(grid, row, new RowStyle(SizeType.Percent, 100));
        AddSpan(grid, ref row, _monsters);
        _monsters.Dock = DockStyle.Fill;
        _monsters.Font = new Font("Microsoft JhengHei UI", 9.5f);
        _monsters.Margin = new Padding(3, 4, 3, 8);

        AddRow(grid, ref row, "怪物等級", _monLevel);
        AddRow(grid, ref row, "怪物閃避", _monAvoid);
        AddRow(grid, ref row, "HP", _hp);
        AddRow(grid, ref row, "EXP", _exp);
        AddRow(grid, ref row, "MP", _mp);
        AddRow(grid, ref row, "物防／魔防", _def);
        AddRow(grid, ref row, "弱點屬性", _weak);
        AddRow(grid, ref row, "強抗屬性", _strong);
        AddRow(grid, ref row, "免疫屬性", _immune);
        AddSpan(grid, ref row, _dropsButton);
        grid.RowCount = row;
        SetRowStyle(grid, row - 1, new RowStyle(SizeType.AutoSize));

        panel.Controls.Add(grid);
        return panel;
    }

    private Control BuildCharacterPanel()
    {
        // 切換物理／魔法、重算命中率時變動最多的區塊：整塊一起畫，不閃爍（左邊怪物面板有清單要捲動，不能這樣做）
        var panel = new CreamPanel { Composited = true, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        AddSpan(grid, ref row, NewTitle("角色"));
        AddRow(grid, ref row, "角色等級", _charLevel);

        var types = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 2, 0, 2) };
        types.Controls.Add(_physical);
        types.Controls.Add(_magical);
        AddRow(grid, ref row, "攻擊類型", types);

        grid.Controls.Add(_mainStatLabel, 0, row);
        grid.Controls.Add(_mainStat, 1, row++);
        grid.Controls.Add(_lukLabel, 0, row);
        grid.Controls.Add(_luk, 1, row++);
        AddSpan(grid, ref row, _magicHint);

        AddSpan(grid, ref row, NewTitle("命中率", top: 10));
        SetRowStyle(grid, row, new RowStyle(SizeType.Absolute, 96));
        AddSpan(grid, ref row, _gauge);
        AddRow(grid, ref row, "1% 命中需求", _acc1);
        AddRow(grid, ref row, "100% 命中需求", _acc100);
        AddRow(grid, ref row, "目前命中", _current);
        AddSpan(grid, ref row, _shortfall);
        AddSpan(grid, ref row, _sameAccLevel);
        AddSpan(grid, ref row, _allPointsLevel);
        grid.RowCount = row + 1;
        SetRowStyle(grid, row, new RowStyle(SizeType.Percent, 100)); // 最後一列吸收多餘高度，內容靠上

        foreach (var c in new Control[] { _charLevel, _mainStat, _luk })
            c.Width = 120;

        panel.Controls.Add(grid);
        return panel;
    }

    /// <summary>指定某一列的高度規則（其餘列維持自動高度）。</summary>
    private static void SetRowStyle(TableLayoutPanel grid, int row, RowStyle style)
    {
        while (grid.RowStyles.Count <= row)
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles[row] = style;
    }

    private static void AddRow(TableLayoutPanel grid, ref int row, string label, Control value)
    {
        grid.Controls.Add(NewLabel(label), 0, row);
        grid.Controls.Add(value, 1, row);
        row++;
    }

    private static void AddSpan(TableLayoutPanel grid, ref int row, Control c)
    {
        grid.Controls.Add(c, 0, row);
        grid.SetColumnSpan(c, 2);
        row++;
    }

    // ───────────── 從遊戲畫面辨識數值 ─────────────

    private AttackType CurrentType => _magical.Checked ? AttackType.Magical : AttackType.Physical;

    /// <summary>依攻擊類型需要讀取的欄位。</summary>
    private static IReadOnlyList<StatField> FieldsFor(AttackType type) => type == AttackType.Physical
        ? new[] { StatField.Level, StatField.Accuracy }
        : new[] { StatField.Level, StatField.Int, StatField.Luk };

    private ScanMessage ApplyScan(ScanResult r)
    {
        var found = new List<string>();
        var missing = new List<string>();
        void Fill(StatField field, int? value, NumericUpDown target)
        {
            if (value is int v)
            {
                target.Value = Math.Clamp(v, (int)target.Minimum, (int)target.Maximum);
                found.Add($"{StatFields.Name(field)} {v}");
            }
            else
            {
                missing.Add(StatFields.Name(field));
            }
        }

        Fill(StatField.Level, r.Level, _charLevel);
        if (CurrentType == AttackType.Physical)
        {
            Fill(StatField.Accuracy, r.Accuracy, _mainStat);
        }
        else
        {
            Fill(StatField.Int, r.Int, _mainStat);
            Fill(StatField.Luk, r.Luk, _luk);
        }
        string? hint = missing.Contains(StatFields.Name(StatField.Accuracy)) ? "（命中率要按「詳細說明」展開才看得到）" : null;
        return GameScanBar.Summarize(found, missing, hint);
    }


    // ───────────── 怪物 ─────────────

    private void FilterMonsters()
    {
        string q = _search.Text.Trim();
        var selected = _monsters.SelectedItem as Monster;
        var matches = MonsterDb.All.Where(m => q.Length == 0
            || m.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || m.Level.ToString() == q).ToArray();

        _updating = true;
        _monsters.BeginUpdate();
        _monsters.Items.Clear();
        _monsters.Items.AddRange(matches);
        if (selected is not null && matches.Contains(selected))
            _monsters.SelectedItem = selected;
        _monsters.EndUpdate();
        _updating = false;
    }

    private void OnMonsterSelected()
    {
        if (_updating || _monsters.SelectedItem is not Monster m)
            return;
        _updating = true;
        _monLevel.Value = Math.Clamp(m.Level, (int)_monLevel.Minimum, (int)_monLevel.Maximum);
        _monAvoid.Value = Math.Clamp(m.Avoid, (int)_monAvoid.Minimum, (int)_monAvoid.Maximum);
        _updating = false;
        ShowMonsterInfo(m);
        Recalculate();
    }

    /// <summary>手動改了怪物等級/閃避且與選取的怪物不同時，視為自訂怪物。</summary>
    private void OnMonsterStatsEdited()
    {
        if (_updating)
            return;
        if (_monsters.SelectedItem is Monster m && (m.Level != Read(_monLevel) || m.Avoid != Read(_monAvoid)))
        {
            _updating = true;
            _monsters.ClearSelected();
            _updating = false;
            ShowMonsterInfo(null);
        }
        Recalculate();
    }

    private void ShowMonsterInfo(Monster? m)
    {
        _hp.Text = m is null ? "—" : m.Hp.ToString("N0");
        _exp.Text = m is null ? "—" : m.Exp.ToString("N0");
        _weak.Text = m is null ? "—" : Monster.Elements(m.Weak);
        _strong.Text = m is null ? "—" : Monster.Elements(m.Strong);
        _immune.Text = m is null ? "—" : Monster.Elements(m.Immune);
        _mp.Text = m?.Mp is int mp ? mp.ToString("N0") : "—";
        _def.Text = m is { PhysDef: int pd, MagicDef: int md } ? $"{pd:N0} ／ {md:N0}" : "—";
        int drops = m?.Drops?.Length ?? 0, maps = m?.Maps?.Length ?? 0;
        _dropsButton.Enabled = drops + maps > 0;
        _dropsButton.Text = drops + maps > 0 ? $"掉落物 {drops} 項、出沒地圖 {maps} 處…" : "掉落物與出沒地圖（無資料）";
    }

    // ───────────── 計算 ─────────────

    private void UpdateAttackType()
    {
        bool magic = _magical.Checked;
        _mainStatLabel.Text = magic ? "智力" : "命中";
        _lukLabel.Visible = _luk.Visible = _magicHint.Visible = magic;
    }

    private void Recalculate()
    {
        if (_updating)
            return;

        var type = _magical.Checked ? AttackType.Magical : AttackType.Physical;
        var r = AccMath.Compute(type, Read(_charLevel), Read(_mainStat), Read(_luk), Read(_monLevel), Read(_monAvoid));
        _gauge.Rate = r.Rate;

        if (type == AttackType.Physical)
        {
            _acc1.Text = $"{r.Acc1:0.0} 命中";
            _acc100.Text = $"{r.Acc100:0.0} 命中";
            _current.Text = $"{r.CharacterAcc:0} 命中";
            double need = Math.Ceiling(r.Acc100) - r.CharacterAcc;
            _shortfall.Text = r.Rate >= 100 || need <= 0 ? "✔ 已達 100% 命中" : $"還差 {need:0} 命中才能 100% 命中";
        }
        else
        {
            _acc1.Text = $"{r.Acc1:0} 魔法命中";
            _acc100.Text = $"{r.Acc100:0} 魔法命中";
            _current.Text = $"{r.CharacterAcc:0} 魔法命中";
            double need = r.Acc100 - r.CharacterAcc;
            _shortfall.Text = r.Rate >= 100 || need <= 0
                ? "✔ 已達 100% 命中"
                : $"還差 {need:0} 魔法命中（約智力 +{need * 10:0}）";
        }
        _shortfall.ForeColor = r.Rate >= 100 ? Color.FromArgb(40, 120, 30) : Color.FromArgb(190, 80, 0);
        UpdateLevelProjection(type, r.Rate >= 100);
    }

    /// <summary>還沒 100% 命中時，估算升到幾級可以 100% 命中：維持目前命中，以及升級點數全點敏捷（物理）或全點智力（魔法）。</summary>
    private void UpdateLevelProjection(AttackType type, bool reached)
    {
        _sameAccLevel.Visible = !reached;
        _allPointsLevel.Visible = !reached;
        if (reached)
            return;

        int level = Read(_charLevel), main = Read(_mainStat), luk = Read(_luk), monLevel = Read(_monLevel), avoid = Read(_monAvoid);
        string Describe(int? target) => target switch
        {
            null => $"{AccMath.MaxCharLevel} 級內達不到",
            int t => $"Lv.{t}（再升 {t - level} 級）",
        };

        int? same = AccMath.LevelFor100(type, level, main, luk, monLevel, avoid);
        string accName = type == AttackType.Physical ? "命中" : "魔法命中";
        string sameText = $"● 維持目前{accName}：{Describe(same)}";
        if (same is null && level < monLevel)
            sameText += $"\n　（等級追上怪物 Lv.{monLevel} 後需求就不再降低）";
        _sameAccLevel.Text = "升到幾級可以 100% 命中？\n" + sameText;

        if (type == AttackType.Physical)
        {
            int? dex = AccMath.LevelFor100(type, level, main, luk, monLevel, avoid, AccMath.AccPerLevelAllDex);
            _allPointsLevel.Text = $"● 全點敏捷（每級 +{AccMath.AccPerLevelAllDex} 命中）：{Describe(dex)}";
        }
        else
        {
            int? intLevel = AccMath.LevelFor100(type, level, main, luk, monLevel, avoid, AccMath.IntPerLevelAllInt);
            _allPointsLevel.Text = $"● 全點智力（每級 +{AccMath.IntPerLevelAllInt}）：{Describe(intLevel)}";
        }
    }

    private static Label NewProjection() => new()
    {
        AutoSize = true,
        MaximumSize = new Size(292, 0),
        ForeColor = Color.FromArgb(120, 95, 60),
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9f),
        Margin = new Padding(3, 2, 3, 0),
    };

    /// <summary>讀取欄位目前的值；正在輸入時以畫面上的文字為準。</summary>
    private static int Read(NumericUpDown n)
    {
        string text = n.Text.Replace(",", "").Trim();
        return int.TryParse(text, out int v) ? (int)Math.Clamp(v, n.Minimum, n.Maximum) : (int)n.Value;
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        _updating = true;
        _charLevel.Value = Math.Clamp(_inputs.CharLevel, 1, 200);
        _mainStat.Value = Math.Clamp(_inputs.MainStat, 0, 9999);
        _luk.Value = Math.Clamp(_inputs.Luk, 0, 9999);
        (_inputs.Type == AttackType.Magical ? _magical : _physical).Checked = true;
        _monLevel.Value = Math.Clamp(_inputs.MonLevel, 1, 250);
        _monAvoid.Value = Math.Clamp(_inputs.MonAvoid, 0, 999);
        _updating = false;

        FilterMonsters();
        var last = MonsterDb.All.FirstOrDefault(m => m.Name == _inputs.MonsterName);
        if (last is not null && last.Level == _inputs.MonLevel && last.Avoid == _inputs.MonAvoid)
        {
            _updating = true;
            _monsters.SelectedItem = last;
            _updating = false;
            ShowMonsterInfo(last);
        }
        else
        {
            ShowMonsterInfo(null);
        }
        UpdateAttackType();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_monsters.SelectedIndex >= 0)
            _monsters.TopIndex = Math.Max(0, _monsters.SelectedIndex - 3);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _inputs.CharLevel = Read(_charLevel);
        _inputs.Type = _magical.Checked ? AttackType.Magical : AttackType.Physical;
        _inputs.MainStat = Read(_mainStat);
        _inputs.Luk = Read(_luk);
        _inputs.MonsterName = (_monsters.SelectedItem as Monster)?.Name;
        _inputs.MonLevel = Read(_monLevel);
        _inputs.MonAvoid = Read(_monAvoid);
        _inputs.Save();
        base.OnFormClosing(e);
    }

    // ───────────── 元件工廠 ─────────────

    private static NumericUpDown NewNumber(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        TextAlign = HorizontalAlignment.Right,
        Width = 110,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 3, 3, 3),
    };

    private static Label NewLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 5, 10, 5),
    };

    private static Label NewValue() => new()
    {
        Text = "—",
        AutoSize = true,
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 10, FontStyle.Bold),
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 5, 3, 5),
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
