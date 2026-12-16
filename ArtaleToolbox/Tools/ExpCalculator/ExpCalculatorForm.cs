using System.Globalization;
using ArtaleToolbox.Common;
using ArtaleToolbox.Common.GameScan;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.ExpTracker;

namespace ArtaleToolbox.Tools.ExpCalculator;

/// <summary>經驗值計算機：輸入等級、目前經驗與練功效率，估算升級所需經驗、時間與次數。</summary>
public sealed class ExpCalculatorForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    private static readonly Color CurrentRow = Color.FromArgb(222, 235, 255);
    private static readonly Color TargetRow = Color.FromArgb(255, 228, 190);
    private static readonly Font BoldRowFont = new("Microsoft JhengHei UI", 10, FontStyle.Bold);

    private readonly ExpInputs _inputs = ExpInputs.Load();

    private readonly NumericUpDown _level = NewNumber(ExpTable.MinLevel, ExpTable.MaxLevel - 1);
    private readonly NumericUpDown _exp = NewNumber(0, ExpTable.ToNext(1));
    private readonly NumericUpDown _target = NewNumber(ExpTable.MinLevel + 1, ExpTable.MaxLevel);
    private readonly NumericUpDown _rate = NewNumber(0, 999_999_999_999);
    private readonly ComboBox _interval = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly Label _expLabel = NewLabel("目前經驗值");
    private readonly Label _expHint = new() { AutoSize = true, ForeColor = Color.FromArgb(150, 115, 80), Margin = new Padding(3, 9, 3, 3) };
    private readonly Label _warning = new()
    {
        Text = "⚠ 目標等級需大於目前等級才能計算。",
        AutoSize = true,
        ForeColor = Color.FromArgb(190, 80, 0),
        Margin = new Padding(4, 2, 4, 2),
        Visible = false,
    };

    private readonly ResultCard _remainingCard = new("還需經驗值", highlight: true);
    private readonly ResultCard _timeCard = new("預估時間");
    private readonly ResultCard _sessionsCard = new("需要練功次數");

    private readonly DataGridView _compareGrid = NewGrid("時間區間", "所需時間", "練功次數");
    private readonly DataGridView _levelGrid = NewGrid("等級", "升級所需經驗", "累計經驗");

    private readonly GameScanBar _scanBar = new("按「擷取並辨識」自動帶入等級與目前經驗值（讀畫面右下角的經驗值條）。", 520)
    {
        Dock = DockStyle.Fill,
        Fields = () => new[] { StatField.Level, StatField.Exp },
        ExpToNext = ExpTable.ToNext,
        // 先用經驗效率的讀法讀右下角經驗值條（等級由經驗值與百分比推算）；讀不到再整張圖找角色資料視窗
        ReadFirst = async shot => await PcHudReader.ReadAsync(shot, null) is { } hud
            ? new ScanResult(hud.Level, null, null, null, hud.Exp)
            : null,
    };

    private bool _loading;      // 載入上次輸入時不重算
    private bool _recalculating; // 重算中調整欄位上限會再觸發事件，避免重入

    public ExpCalculatorForm()
    {
        Icon = ArtaleToolbox.Platform.AppShell.AppIcon;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);

        Text = $"經驗值計算機 - {AppShell.AppName}";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBack;
        Font = new Font("Microsoft JhengHei UI", 10);
        ClientSize = new Size(580, 790);

        foreach (int m in ExpEstimate.Intervals)
            _interval.Items.Add(new IntervalItem(m));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(16, 12, 16, 8),
            BackColor = PageBack,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 讀取遊戲數值
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 輸入
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));   // 結果卡
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 警告
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // 表格
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 資料來源
        root.Controls.Add(_scanBar, 0, 0);
        root.Controls.Add(BuildInputs(), 0, 1);
        root.Controls.Add(BuildResults(), 0, 2);
        root.Controls.Add(_warning, 0, 3);
        root.Controls.Add(BuildTabs(), 0, 4);
        root.Controls.Add(new Label
        {
            Text = "經驗公式參考 artale-tools 經驗值計算機（標示最後驗證 2026-08-08），遊戲改版可能有差異，請以遊戲內為準。",
            AutoSize = true,
            MaximumSize = new Size(548, 0),
            ForeColor = Color.FromArgb(150, 115, 80),
            Font = new Font("Microsoft JhengHei UI", 8.5f),
            Margin = new Padding(4, 6, 4, 0),
        }, 0, 5);

        Controls.Add(root);
        var header = new WoodHeader("經驗值計算機", "算出升到目標等級還差多少經驗、要花多久") { Dock = DockStyle.Top, Height = 88 };
        header.Controls.Add(new BackToMenuButton(BackButtonLook.OnWood)
        {
            Location = new Point(12, 12),
            Size = BackToMenuButton.LogicalSizeFor(BackButtonLook.OnWood),
        });
        Controls.Add(header);
        ResumeLayout(true);

        LoadInputs();
        _scanBar.Apply = ApplyScan;

        foreach (var n in new[] { _level, _exp, _target, _rate })
        {
            n.ValueChanged += (_, _) => Recalculate();
            n.TextChanged += (_, _) => Recalculate(); // 打字時即時更新，不必離開欄位
        }
        _interval.SelectedIndexChanged += (_, _) => Recalculate();
        Recalculate();
    }

    // ───────────── 從遊戲畫面帶入 ─────────────

    /// <summary>填入辨識到的等級與目前經驗值；目標等級不高於目前等級時改成下一級。</summary>
    private ScanMessage ApplyScan(ScanResult r)
    {
        var found = new List<string>();
        var missing = new List<string>();

        if (r.Level is int level)
        {
            _level.Value = Math.Clamp(level, (int)_level.Minimum, (int)_level.Maximum); // 會重算並更新經驗值上限
            if (_target.Value <= _level.Value)
                _target.Value = Math.Min(_level.Value + 1, _target.Maximum);
            found.Add($"等級 {level}");
        }
        else
        {
            missing.Add("等級");
        }

        if (r.Exp is long exp)
        {
            _exp.Value = Math.Clamp(exp, 0, (long)_exp.Maximum);
            found.Add($"經驗值 {exp:N0}");
        }
        else
        {
            missing.Add("經驗值");
        }

        if (found.Count == 0)
            return new ScanMessage($"{DateTime.Now:HH:mm:ss} 讀不到經驗值：請確認畫面右下角的經驗值條沒有被擋住（或打開角色資料視窗）後再試。", true);
        var message = GameScanBar.Summarize(found, missing);
        // 遊戲顯示的升級所需經驗和經驗表不同時提醒（遊戲改版或表格有誤，計算結果可能不準）
        if (r.Level is int lv && r.ExpNeeded is long needed && needed != ExpTable.ToNext(lv))
            return new ScanMessage($"{message.Text}。注意：遊戲顯示 {lv} 級升級需要 {needed:N0}，經驗表是 {ExpTable.ToNext(lv):N0}，計算結果可能不準。", true);
        return message;
    }

    // ───────────── 版面 ─────────────

    private Control BuildInputs()
    {
        var panel = new CreamPanel { Composited = true, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(14, 12, 14, 10), Margin = new Padding(0, 0, 0, 10) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        grid.Controls.Add(NewLabel("目前等級"), 0, 0);
        grid.Controls.Add(_level, 1, 0);
        grid.Controls.Add(NewLabel("目標等級"), 2, 0);
        grid.Controls.Add(_target, 3, 0);

        grid.Controls.Add(_expLabel, 0, 1);
        grid.Controls.Add(_exp, 1, 1);
        grid.Controls.Add(_expHint, 2, 1);
        grid.SetColumnSpan(_expHint, 2);

        grid.Controls.Add(NewLabel("時間間隔"), 0, 2);
        grid.Controls.Add(_interval, 1, 2);
        grid.Controls.Add(NewLabel("該時間經驗值"), 2, 2);
        grid.Controls.Add(_rate, 3, 2);

        var tip = new Label
        {
            Text = "先在練功地點實測一段時間（例如 10 分鐘）拿到多少經驗，填進「該時間經驗值」。",
            AutoSize = true,
            ForeColor = Color.FromArgb(150, 115, 80),
            Font = new Font("Microsoft JhengHei UI", 9),
            Margin = new Padding(3, 8, 3, 0),
        };
        grid.Controls.Add(tip, 0, 3);
        grid.SetColumnSpan(tip, 4);

        foreach (var c in new Control[] { _level, _exp, _target, _rate, _interval })
        {
            c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            c.Margin = new Padding(3, 4, 12, 4);
        }

        panel.Controls.Add(grid);
        return panel;
    }

    private Control BuildResults()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = new Padding(0), BackColor = PageBack };
        for (int i = 0; i < 3; i++)
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        foreach (var card in new[] { _remainingCard, _timeCard, _sessionsCard })
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 8, 0);
            row.Controls.Add(card);
        }
        _sessionsCard.Margin = new Padding(0);
        return row;
    }

    private Control BuildTabs()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0), Padding = new Point(14, 4) };
        foreach (var (title, grid) in new[] { ("升級時間比較", _compareGrid), ("等級經驗值表", _levelGrid) })
        {
            var page = new TabPage(title) { BackColor = Color.White, Padding = new Padding(0) };
            grid.Dock = DockStyle.Fill;
            page.Controls.Add(grid);
            tabs.TabPages.Add(page);
        }
        return tabs;
    }

    // ───────────── 計算 ─────────────

    private void Recalculate()
    {
        if (_loading || _recalculating)
            return;
        _recalculating = true;
        try
        {
            RecalculateCore();
        }
        finally
        {
            _recalculating = false;
        }
    }

    private void RecalculateCore()
    {

        int level = (int)Read(_level);
        int target = (int)Read(_target);
        int interval = (_interval.SelectedItem as IntervalItem)?.Minutes ?? 10;
        long rate = (long)Read(_rate);

        // 目前經驗值上限跟著目前等級變動
        long maxExp = ExpTable.ToNext(level);
        if (_exp.Maximum != maxExp)
        {
            if (_exp.Value > maxExp) _exp.Value = maxExp;
            _exp.Maximum = maxExp;
        }
        long exp = (long)Math.Min(Read(_exp), maxExp);
        _expHint.Text = maxExp > 0
            ? $"0 – {maxExp:N0}（約 {(double)exp / maxExp:0.00%}）"
            : "";

        bool valid = target > level;
        bool hasRate = rate > 0;
        long remaining = ExpTable.Remaining(level, exp, target);
        _warning.Visible = !valid;

        _remainingCard.Value = valid ? remaining.ToString("N0") : "—";
        _remainingCard.Note = valid ? $"Lv.{level} → Lv.{target}" : "";
        _timeCard.Value = valid && hasRate ? ExpEstimate.FormatDuration(ExpEstimate.Minutes(remaining, rate, interval)) : "—";
        _timeCard.Note = hasRate ? "" : "請填入該時間經驗值";
        _sessionsCard.Value = valid && hasRate ? $"{ExpEstimate.Sessions(remaining, rate):N0} 次" : "—";
        _sessionsCard.Note = $"（每次 {ExpEstimate.IntervalLabel(interval)}）";

        FillCompare(valid && hasRate && remaining > 0, remaining, rate, interval);
        FillLevels(level, target);
    }

    private void FillCompare(bool ok, long remaining, long rate, int interval)
    {
        _compareGrid.Rows.Clear();
        string time = ok ? ExpEstimate.FormatDuration(ExpEstimate.Minutes(remaining, rate, interval)) : "—";
        foreach (int m in ExpEstimate.Intervals)
        {
            string sessions = ok ? $"{ExpEstimate.SessionsFor(remaining, rate, interval, m):N0} 次" : "—";
            int i = _compareGrid.Rows.Add(ExpEstimate.IntervalLabel(m), time, sessions);
            if (m == interval)
                HighlightRow(_compareGrid.Rows[i], TargetRow);
        }
    }

    private void FillLevels(int level, int target)
    {
        int from = Math.Max(ExpTable.MinLevel, Math.Min(level, target) - 2);
        int to = Math.Min(ExpTable.MaxLevel, Math.Max(level, target) + 2);
        int scrollTo = _levelGrid.FirstDisplayedScrollingRowIndex;

        _levelGrid.Rows.Clear();
        for (int lv = from; lv <= to; lv++)
        {
            string name = lv == level ? $"{lv}　目前" : lv == target ? $"{lv}　目標" : lv.ToString();
            string toNext = lv >= ExpTable.MaxLevel ? "—" : ExpTable.ToNext(lv).ToString("N0");
            int i = _levelGrid.Rows.Add(name, toNext, ExpTable.Cumulative(lv).ToString("N0"));
            if (lv == level) HighlightRow(_levelGrid.Rows[i], CurrentRow);
            else if (lv == target) HighlightRow(_levelGrid.Rows[i], TargetRow);
        }
        if (scrollTo > 0 && scrollTo < _levelGrid.RowCount)
            _levelGrid.FirstDisplayedScrollingRowIndex = scrollTo;
    }

    private static void HighlightRow(DataGridViewRow row, Color color)
    {
        row.DefaultCellStyle.BackColor = color;
        row.DefaultCellStyle.SelectionBackColor = color;
        row.DefaultCellStyle.Font = BoldRowFont;
    }

    /// <summary>讀取欄位目前的值；使用者正在輸入時以畫面上的文字為準（尚未按 Enter 也算）。</summary>
    private static decimal Read(NumericUpDown n)
    {
        string text = n.Text.Replace(",", "").Trim();
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v))
            return Math.Clamp(Math.Floor(v), n.Minimum, n.Maximum);
        return n.Value;
    }

    // ───────────── 輸入值保存 ─────────────

    private void LoadInputs()
    {
        _loading = true;
        _level.Value = Math.Clamp(_inputs.CurrentLevel, (int)_level.Minimum, (int)_level.Maximum);
        _exp.Maximum = ExpTable.ToNext((int)_level.Value);
        _exp.Value = Math.Clamp(_inputs.CurrentExp, 0, (long)_exp.Maximum);
        _target.Value = Math.Clamp(_inputs.TargetLevel, (int)_target.Minimum, (int)_target.Maximum);
        _rate.Value = Math.Clamp(_inputs.ExpPerInterval, 0, (long)_rate.Maximum);
        int idx = ExpEstimate.Intervals.ToList().IndexOf(_inputs.IntervalMinutes);
        _interval.SelectedIndex = idx >= 0 ? idx : ExpEstimate.Intervals.ToList().IndexOf(10);
        _loading = false;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _inputs.CurrentLevel = (int)Read(_level);
        _inputs.CurrentExp = (long)Read(_exp);
        _inputs.TargetLevel = (int)Read(_target);
        _inputs.IntervalMinutes = (_interval.SelectedItem as IntervalItem)?.Minutes ?? 10;
        _inputs.ExpPerInterval = (long)Read(_rate);
        _inputs.Save();
        base.OnFormClosing(e);
    }

    // ───────────── 元件工廠 ─────────────

    private static NumericUpDown NewNumber(long min, long max) => new()
    {
        Minimum = min,
        Maximum = max,
        ThousandsSeparator = true,
        TextAlign = HorizontalAlignment.Right,
        Width = 130,
    };

    private static Label NewLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 4, 8, 4),
    };

    private static DataGridView NewGrid(params string[] headers)
    {
        var grid = new DataGridView
        {
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToResizeColumns = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = Color.FromArgb(236, 222, 192),
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 30,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            StandardTab = true,
        };
        grid.RowTemplate.Height = 26;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(128, 82, 44),
            ForeColor = Color.White,
            SelectionBackColor = Color.FromArgb(128, 82, 44),
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(6, 0, 6, 0),
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = Gfx.Ink,
            SelectionBackColor = Color.White,   // 唯讀表格，不顯示選取色
            SelectionForeColor = Gfx.Ink,
            Padding = new Padding(6, 0, 6, 0),
        };
        for (int i = 0; i < headers.Length; i++)
        {
            var col = new DataGridViewTextBoxColumn { HeaderText = headers[i], SortMode = DataGridViewColumnSortMode.NotSortable };
            if (i > 0)
            {
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            grid.Columns.Add(col);
        }
        // 「所需時間」較長，給比較寬的欄位
        if (headers.Length == 3 && headers[1] == "所需時間")
            grid.Columns[1].FillWeight = 180;
        grid.SelectionChanged += (_, _) => grid.ClearSelection();
        return grid;
    }

    private sealed record IntervalItem(int Minutes)
    {
        public override string ToString() => ExpEstimate.IntervalLabel(Minutes);
    }
}
