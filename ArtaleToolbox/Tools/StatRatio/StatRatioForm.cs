using ArtaleToolbox.Common;
using ArtaleToolbox.Common.GameScan;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.StatRatio;

/// <summary>
/// 屬攻比計算機：選武器、填表攻與主、副屬性（都照抄能力值視窗），反推遊戲實際用的攻擊力與熟練度，
/// 算出加 1 攻擊力等於加幾點主屬性。畫面上的「攻擊」不一定包含所有來源（例如淬鍊），所以不拿來算；
/// 下方可以比較兩種變化（例如兩件裝備）各讓表攻提高多少。數值一改就即時重算。
/// </summary>
public sealed class StatRatioForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color Muted = Color.FromArgb(150, 115, 80);
    private static readonly Color Accent = Color.FromArgb(200, 85, 15);
    private static readonly Color Bad = Color.FromArgb(180, 40, 30);

    private readonly StatRatioInputs _inputs = StatRatioInputs.Load();

    private readonly ComboBox _weapon = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 8, 3) };
    private readonly NumericUpDown _min = NewNumber(0, 999999);
    private readonly NumericUpDown _max = NewNumber(0, 999999);
    private readonly NumericUpDown _main = NewNumber(0, 99999);
    private readonly NumericUpDown _secondary = NewNumber(0, 99999);

    // 從遊戲畫面辨識表攻與主、副屬性
    private readonly GameScanBar _scanBar = new(
        "在遊戲中打開角色資料視窗並展開「詳細說明」（看得到表攻與力量、敏捷、智力、幸運），選好武器後按「擷取並辨識」。", 760)
    { Dock = DockStyle.Fill };
    private readonly Label _mainLabel = NewLabel("主屬性"), _secondaryLabel = NewLabel("副屬性");
    private readonly Label _derived = NewHint("");
    private readonly Label _status = NewHint("");

    // 結果
    private readonly Label _ratioTitle = new() { AutoSize = true, ForeColor = Muted, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 10) };
    private readonly Label _ratio = new() { AutoSize = true, ForeColor = Accent, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 26, FontStyle.Bold), Margin = new Padding(3, 2, 3, 2) };
    private readonly Label _ratioDetail = new() { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Gfx.Ink, BackColor = Color.Transparent, Margin = new Padding(3, 4, 3, 0) };

    private readonly ChangeFields _a = new("A"), _b = new("B");
    private readonly Label _verdict = new() { AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Accent, BackColor = Color.Transparent, Font = new Font("Microsoft JhengHei UI", 11, FontStyle.Bold), Margin = new Padding(3, 10, 3, 0) };

    private bool _loading;

    public StatRatioForm()
    {
        Icon = AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"屬攻比計算機 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(880, 720);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(16, 12, 16, 12), BackColor = PageBack };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(_scanBar, 0, 0);
        root.SetColumnSpan(_scanBar, 2);
        root.Controls.Add(BuildInputPanel(), 0, 1);
        root.Controls.Add(BuildResultPanel(), 1, 1);
        _scanBar.Fields = () => new[] { StatField.Damage, StatField.Str, StatField.Dex, StatField.Luk };
        _scanBar.Apply = ApplyScan;
        Controls.Add(root);

        var header = new WoodHeader("屬攻比計算機", "加 1 點攻擊力，等於加幾點主屬性") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        _weapon.Items.AddRange(Weapon.All.ToArray<object>());
        LoadInputs();

        _weapon.SelectedIndexChanged += (_, _) => Recalculate();
        foreach (var n in new[] { _min, _max, _main, _secondary }.Concat(_a.Numbers).Concat(_b.Numbers))
        {
            n.ValueChanged += (_, _) => Recalculate();
            n.TextChanged += (_, _) => Recalculate();
        }
        Recalculate();
    }

    // ───────────── 版面 ─────────────

    private Control BuildInputPanel()
    {
        var panel = new CreamPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(14, 10, 14, 12) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int row = 0;
        void Span(Control c) { grid.Controls.Add(c, 0, row); grid.SetColumnSpan(c, 2); row++; }
        void Pair(Control label, Control field) { grid.Controls.Add(label, 0, row); grid.Controls.Add(field, 1, row); row++; }

        Span(NewTitle("武器"));
        Pair(NewLabel("武器種類"), _weapon);
        Span(NewHint("括號是武器係數；有兩個數字的，前面算最大傷害、後面算最小傷害。"));

        Span(NewTitle("角色數值（照抄能力值視窗）", top: 10));
        Pair(NewLabel("表攻最小"), _min);
        Pair(NewLabel("表攻最大"), _max);
        Pair(_mainLabel, _main);
        Pair(_secondaryLabel, _secondary);
        Span(NewHint("主、副屬性填加上裝備後的總和（例如 300 (+45) 填 345）。攻擊力與熟練度會從這些數字反推，不用填。"));
        Span(_status);
        Span(_derived);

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

        var ratioPanel = new CreamPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(16, 10, 16, 14), Margin = new Padding(0, 0, 0, 8), Composited = true };
        var ratioFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
        ratioFlow.Controls.AddRange(new Control[] { _ratioTitle, _ratio, _ratioDetail });
        ratioPanel.Controls.Add(ratioFlow);
        column.Controls.Add(ratioPanel, 0, 0);

        var compare = new CreamPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 12), Composited = true };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
        body.Controls.Add(NewTitle("比較兩種變化"));
        body.Controls.Add(NewHint("例如兩件裝備、或加點方向：填各自會增加（或減少，填負數）多少，看表攻誰提高得多。"));
        var pair = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, BackColor = Color.Transparent, Dock = DockStyle.Top, Margin = new Padding(0, 6, 0, 0) };
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pair.Controls.Add(_a.Panel, 0, 0);
        pair.Controls.Add(_b.Panel, 1, 0);
        body.Controls.Add(pair);
        body.Controls.Add(_verdict);
        compare.Controls.Add(body);
        column.Controls.Add(compare, 0, 1);
        return column;
    }

    // ───────────── 計算 ─────────────

    private Weapon SelectedWeapon => _weapon.SelectedItem as Weapon ?? Weapon.All[0];

    private void Recalculate()
    {
        if (_loading)
            return;
        var w = SelectedWeapon;
        _mainLabel.Text = $"主屬性（{w.MainStat}）";
        _secondaryLabel.Text = $"副屬性（{w.SecondaryStat}）";
        _a.SetStatNames(w);
        _b.SetStatNames(w);

        string? error = Read(_max) <= 0 ? "表攻最大要大於 0。"
            : Read(_min) > Read(_max) ? "表攻最小不能大於最大。"
            : Read(_main) <= 0 ? "主屬性要大於 0。"
            : null;
        _status.ForeColor = Bad;
        _status.Text = error ?? "";
        if (error is not null)
        {
            ClearResults();
            return;
        }

        var build = Build.FromDisplay(w, Read(_min), Read(_max), Read(_main), Read(_secondary));
        double attack = build.Attack, mastery = build.Mastery;
        // 熟練度一定在 10%～100% 之間（再留一點捨去誤差）；超出範圍代表武器選錯或數字抄錯
        if (mastery is < 0.08 or > 1.02)
        {
            _status.Text = $"反推熟練度是 {mastery * 100:0}%，不合理：請確認武器種類、表攻與主、副屬性有沒有抄錯。";
            ClearResults();
            return;
        }
        _derived.ForeColor = Gfx.Ink;
        _derived.Text = $"反推實際攻擊力：{attack:0.#}（畫面上的攻擊不一定包含淬鍊等所有來源）\n反推熟練度：{mastery * 100:0}%";

        _ratioTitle.Text = $"{w.Name}，攻擊力 {attack:0}";
        _ratio.Text = $"1 攻擊力 ≈ {build.RatioByMax:0.00} {w.MainStat}";
        double perAttack = build.KMax / 100, perMain = w.MaxCoef * attack / 100;
        _ratioDetail.Text =
            $"加 1 攻擊力，表攻最大 +{perAttack:0.0}；加 1 {w.MainStat}，表攻最大 +{perMain:0.00}。\n"
            + $"看平均傷害（含熟練度 {mastery * 100:0}%）：1 攻擊力 ≈ {build.RatioByAverage:0.00} {w.MainStat}。\n"
            + $"副屬性（{w.SecondaryStat}）每點約等於 {1 / w.MaxCoef:0.00} {w.MainStat}。"
            + "攻擊力越高，屬攻比越低（加攻擊力越不划算）。不受怪物防禦、技能倍率與暴擊影響。";

        var a = _a.Apply(build);
        var b = _b.Apply(build);
        _a.Show(build, a);
        _b.Show(build, b);
        double gainA = a.Average - build.Average, gainB = b.Average - build.Average;
        _verdict.Text = Math.Abs(gainA - gainB) < 0.05
            ? "兩種變化的效果差不多。"
            : $"{(gainA > gainB ? "A" : "B")} 比較好：平均傷害多提高 {Math.Abs(gainA - gainB):0.0}（約 {Math.Abs(gainA - gainB) / build.Average * 100:0.0}%）。";
        SaveInputs();
    }

    // ───────────── 從遊戲畫面辨識 ─────────────

    /// <summary>依目前武器把辨識到的數值填進表攻與主、副屬性（拳套、短劍的副屬性是力量＋敏捷）。</summary>
    private ScanMessage ApplyScan(ScanResult r)
    {
        var w = SelectedWeapon;
        var found = new List<string>();
        var missing = new List<string>();
        int? Stat(string name) => name switch
        {
            "力量" => r.Str,
            "敏捷" => r.Dex,
            "幸運" => r.Luk,
            "力量＋敏捷" => r.Str + r.Dex,
            _ => null,
        };
        void Fill(string label, int? value, NumericUpDown target)
        {
            if (value is int v)
            {
                target.Value = Math.Clamp(v, (int)target.Minimum, (int)target.Maximum);
                found.Add($"{label} {v}");
            }
            else
            {
                missing.Add(label);
            }
        }

        _loading = true; // 全部填完再重算一次
        if (r.Damage is var (min, max))
        {
            _max.Value = Math.Clamp(max, (int)_max.Minimum, (int)_max.Maximum);
            _min.Value = Math.Clamp(min, (int)_min.Minimum, (int)_min.Maximum);
            found.Add($"表攻 {min} ~ {max}");
        }
        else
        {
            missing.Add("表攻");
        }
        Fill(w.MainStat, Stat(w.MainStat), _main);
        Fill(w.SecondaryStat, Stat(w.SecondaryStat), _secondary);
        _loading = false;
        Recalculate();
        return GameScanBar.Summarize(found, missing, "（要展開「詳細說明」，並確認武器種類選對）");
    }

    private void ClearResults()
    {
        _ratio.Text = "—";
        _ratioDetail.Text = "";
        _derived.Text = "";
        _verdict.Text = "";
        _a.Clear();
        _b.Clear();
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        _loading = true;
        static decimal Clamp(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);
        _weapon.SelectedItem = Weapon.All.FirstOrDefault(w => w.Name == _inputs.Weapon) ?? Weapon.All[0];
        _min.Value = Clamp(_min, _inputs.MinDamage);
        _max.Value = Clamp(_max, _inputs.MaxDamage);
        _main.Value = Clamp(_main, _inputs.Main);
        _secondary.Value = Clamp(_secondary, _inputs.Secondary);
        _a.Load(_inputs.OptionA);
        _b.Load(_inputs.OptionB);
        _loading = false;
    }

    private void SaveInputs()
    {
        _inputs.Weapon = SelectedWeapon.Name;
        _inputs.MinDamage = (int)Read(_min);
        _inputs.MaxDamage = (int)Read(_max);
        _inputs.Main = (int)Read(_main);
        _inputs.Secondary = (int)Read(_secondary);
        _inputs.OptionA = _a.ToInput();
        _inputs.OptionB = _b.ToInput();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveInputs();
        _inputs.Save();
        base.OnFormClosing(e);
    }

    // ───────────── 元件 ─────────────

    /// <summary>讀取欄位目前的值；正在輸入時以畫面上的文字為準。</summary>
    private static double Read(NumericUpDown n)
    {
        string text = n.Text.Replace(",", "").Trim();
        return (double)(decimal.TryParse(text, out decimal v) ? Math.Clamp(v, n.Minimum, n.Maximum) : n.Value);
    }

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
        MaximumSize = new Size(310, 0),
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

    /// <summary>比較區的一欄：攻擊力、主屬性、副屬性的增減，與算出來的新表攻。</summary>
    private sealed class ChangeFields
    {
        public readonly TableLayoutPanel Panel;
        private readonly NumericUpDown _attack = NewNumber(-9999, 9999);
        private readonly NumericUpDown _main = NewNumber(-99999, 99999);
        private readonly NumericUpDown _secondary = NewNumber(-99999, 99999);
        private readonly Label _mainLabel = NewLabel("主屬性 +"), _secondaryLabel = NewLabel("副屬性 +");
        private readonly Label _result = new() { AutoSize = true, MaximumSize = new Size(210, 0), ForeColor = Gfx.Ink, BackColor = Color.Transparent, Margin = new Padding(3, 6, 3, 0) };

        public ChangeFields(string name)
        {
            Panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Top, BackColor = Color.Transparent, Margin = new Padding(0, 0, 12, 0) };
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var title = NewTitle($"變化 {name}");
            Panel.Controls.Add(title, 0, 0);
            Panel.SetColumnSpan(title, 2);
            Panel.Controls.Add(NewLabel("攻擊力 +"), 0, 1);
            Panel.Controls.Add(_attack, 1, 1);
            Panel.Controls.Add(_mainLabel, 0, 2);
            Panel.Controls.Add(_main, 1, 2);
            Panel.Controls.Add(_secondaryLabel, 0, 3);
            Panel.Controls.Add(_secondary, 1, 3);
            Panel.Controls.Add(_result, 0, 4);
            Panel.SetColumnSpan(_result, 2);
        }

        public IEnumerable<NumericUpDown> Numbers => new[] { _attack, _main, _secondary };

        public void SetStatNames(Weapon w)
        {
            _mainLabel.Text = $"{w.MainStat} +";
            _secondaryLabel.Text = $"{w.SecondaryStat} +";
        }

        public Build Apply(Build b) => b.Plus(Read(_attack), Read(_main), Read(_secondary));

        public void Show(Build before, Build after)
        {
            if (after.Attack <= 0 || after.Max <= 0)
            {
                _result.ForeColor = Bad;
                _result.Text = "減太多了，攻擊力或表攻變成 0 以下。";
                return;
            }
            _result.ForeColor = Gfx.Ink;
            double gain = after.Average - before.Average;
            _result.Text = $"表攻 {Math.Floor(after.Min):0} ~ {Math.Floor(after.Max):0}\n"
                + $"最大 {after.Max - before.Max:+0.0;-0.0;0}\n"
                + $"平均 {gain:+0.0;-0.0;0}（{gain / before.Average * 100:+0.0;-0.0;0}%）";
        }

        public void Clear() => _result.Text = "";

        public void Load(StatRatioInputs.Change c)
        {
            _attack.Value = Math.Clamp(c.Attack, _attack.Minimum, _attack.Maximum);
            _main.Value = Math.Clamp(c.Main, _main.Minimum, _main.Maximum);
            _secondary.Value = Math.Clamp(c.Secondary, _secondary.Minimum, _secondary.Maximum);
        }

        public StatRatioInputs.Change ToInput() => new()
        {
            Attack = (int)Read(_attack),
            Main = (int)Read(_main),
            Secondary = (int)Read(_secondary),
        };
    }
}
