using System.Runtime.InteropServices;
using GameToolbox.Common;
using GameToolbox.Platform;
using GameToolbox.Tools.ExpCalculator;
using GameToolbox.Tools.RespawnTimer;
using RespawnSettings = GameToolbox.Tools.RespawnTimer.Settings;

namespace GameToolbox.Tools.ExpTracker;

/// <summary>
/// 置頂的經驗效率浮窗。開始後每隔固定秒數擷取遊戲視窗，
/// 讀右下經驗值條的經驗值（等級由經驗值與百分比推算），算出每小時經驗、已獲得經驗與預估升級時間。左鍵拖曳移動，右鍵開選單。
/// </summary>
public sealed class TrackerForm : Form
{
    private readonly TrackerSettings _settings = TrackerSettings.Load();
    private readonly ExpSession _session = new();
    private readonly ExpSnapshotReader _reader = new();
    private readonly RespawnCounter _respawn = new(RespawnSettings.Load()); // 合併顯示的生怪倒數，與生怪倒數工具共用設定
    private readonly ToolStripMenuItem _showRespawnItem = new("顯示生怪倒數");
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 100 }; // 生怪倒數要即時更新秒數
    private readonly TrackerView _view = new() { Dock = DockStyle.Fill };
    private readonly ToolStripMenuItem _themeMenu = new("外觀");
    private readonly ToolStripMenuItem _intervalMenu = new("擷取間隔");
    private readonly BackToMenuButton _backButton = new(BackButtonLook.Adventure);
    private WindowInfo? _source;
    private KeyboardHook? _hook;
    private bool _dialogOpen;
    private bool _reading;

    // 讀不到時 1 秒後馬上重讀（畫面常只是被特效、傷害數字擋一下），連續失敗 3 次才顯示錯誤
    private const int MissesBeforeError = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);
    private int _misses;
    private DateTime _nextRead = DateTime.MaxValue;
    private string? _error;
    private Point _dragStart;

    public TrackerForm()
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        Text = "經驗效率";
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        Location = _settings.WindowX is int x && _settings.WindowY is int y
            ? new Point(x, y)
            : new Point(Screen.PrimaryScreen!.WorkingArea.Right - 270, 220);

        _view.Controls.Add(_backButton);
        Controls.Add(_view);
        _view.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) _dragStart = e.Location; };
        _view.MouseMove += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y);
        };

        ContextMenuStrip = BuildMenu();
        _view.ContextMenuStrip = ContextMenuStrip;
        ApplyTheme(TrackerTheme.FromId(_settings.Theme));

        _source = SourceWindowForm.GuessSource(WindowCapture.ListWindows(), _settings);
        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            _hook = new KeyboardHook();
            _hook.KeyPressed += OnGlobalKey;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{ex.Message}\n熱鍵將無法使用，只能從右鍵選單操作。", "經驗效率");
        }
        Render();
    }

    // 浮窗不要出現在螢幕擷取裡：備援的螢幕截圖不會截到自己蓋住的狀態列，分享螢幕時也不會被看到（Windows 10 2004 起支援）
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1, DWMWCP_ROUND = 2;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE);
        ApplyCorners();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ClientSize = LogicalToDeviceUnits(_view.Theme.SizeFor(_settings.ShowRespawn));
        PlaceBackButton(_view.Theme);
    }

    private void ApplyCorners()
    {
        if (!IsHandleCreated)
            return;
        int pref = _view.Theme.RoundedCorners ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
        DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
    }

    // ───────────── 選單 ─────────────

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("選擇擷取視窗…", null, (_, _) => ChooseSource());
        menu.Items.Add("按鍵設定…", null, (_, _) => ShowDialogPaused(new TrackerKeysForm(_settings)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("開始／暫停", null, (_, _) => ToggleStart());
        menu.Items.Add("重置", null, (_, _) => ResetSession());
        menu.Items.Add("立即讀取一次", null, (_, _) => _ = ReadOnceAsync());
        menu.Items.Add(new ToolStripSeparator());

        var respawn = new ToolStripMenuItem("生怪倒數");
        _showRespawnItem.Click += (_, _) => SetShowRespawn(!_settings.ShowRespawn);
        respawn.DropDownItems.Add(_showRespawnItem);
        respawn.DropDownItems.Add("立即重置", null, (_, _) => { _respawn.Reset(); SetShowRespawn(true); });
        respawn.DropDownItems.Add("停止計時", null, (_, _) => { _respawn.Stop(); Render(); });
        respawn.DropDownItems.Add(new ToolStripSeparator());
        respawn.DropDownItems.Add("按鍵設定…", null, (_, _) => ShowDialogPaused(new KeySettingsForm(_respawn.Settings)));
        respawn.DropDownItems.Add("計時設定…", null, (_, _) => ShowDialogPaused(new GameToolbox.Tools.RespawnTimer.SettingsForm(_respawn.Settings)));
        menu.Items.Add(respawn);
        menu.Items.Add(new ToolStripSeparator());

        foreach (int sec in TrackerSettings.Intervals)
        {
            _intervalMenu.DropDownItems.Add(new ToolStripMenuItem($"{sec} 秒", null, (_, _) =>
            {
                _settings.IntervalSeconds = sec;
                _settings.Save();
                if (_session.State == SessionState.Running && !_reading)
                    _nextRead = DateTime.Now.AddSeconds(sec);
                SyncMenuChecks();
            }) { Tag = sec });
        }
        menu.Items.Add(_intervalMenu);

        foreach (var theme in TrackerTheme.All)
        {
            _themeMenu.DropDownItems.Add(new ToolStripMenuItem(theme.Name, null, (_, _) =>
            {
                ApplyTheme(theme);
                _settings.Theme = theme.Id;
                _settings.Save();
            }) { Tag = theme });
        }
        menu.Items.Add(_themeMenu);

        var opacity = new ToolStripMenuItem("透明度");
        foreach (int pct in new[] { 100, 90, 75, 60, 45 })
        {
            opacity.DropDownItems.Add($"{pct}%", null, (_, _) =>
            {
                Opacity = pct / 100.0;
                _settings.Opacity = Opacity;
                _settings.Save();
            });
        }
        menu.Items.Add(opacity);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("回到工具目錄", null, (_, _) => Close());
        menu.Items.Add("結束程式", null, (_, _) => AppShell.Exit());
        SyncMenuChecks();
        return menu;
    }

    private void SyncMenuChecks()
    {
        foreach (ToolStripMenuItem item in _intervalMenu.DropDownItems)
            item.Checked = (int)item.Tag! == _settings.IntervalSeconds;
        foreach (ToolStripMenuItem item in _themeMenu.DropDownItems)
            item.Checked = ReferenceEquals(item.Tag, _view.Theme);
        _showRespawnItem.Checked = _settings.ShowRespawn;
    }

    /// <summary>開／關浮窗下方的生怪倒數列（浮窗高度跟著變）。</summary>
    private void SetShowRespawn(bool show)
    {
        if (_settings.ShowRespawn != show)
        {
            _settings.ShowRespawn = show;
            _settings.Save();
            ClientSize = LogicalToDeviceUnits(_view.Theme.SizeFor(show));
        }
        SyncMenuChecks();
        Render();
    }

    private void ApplyTheme(TrackerTheme theme)
    {
        _view.Theme = theme;
        PlaceBackButton(theme);
        BackColor = theme.Background;
        ClientSize = LogicalToDeviceUnits(theme.SizeFor(_settings.ShowRespawn));
        SyncMenuChecks();
        ApplyCorners();
        Render();
    }

    private void PlaceBackButton(TrackerTheme theme)
    {
        var look = theme.Adventure ? BackButtonLook.Adventure : BackButtonLook.Minimal;
        _backButton.Look = look;
        _backButton.Size = LogicalToDeviceUnits(BackToMenuButton.LogicalSizeFor(look));
        int offset = theme.Adventure ? 10 : 5;
        _backButton.Location = new Point(LogicalToDeviceUnits(offset), LogicalToDeviceUnits(offset));
    }

    private void ChooseSource()
    {
        var dialog = new SourceWindowForm(_settings, _source?.Handle ?? IntPtr.Zero);
        _dialogOpen = true;
        try
        {
            using (dialog)
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Selected is not { } w)
                    return;
                _source = w;
                _settings.SourceTitle = w.Title;
                _settings.SourceProcess = w.ProcessName;
                _settings.Save();
                _reader.ForgetPosition();
                _error = null;
                _misses = 0;
            }
        }
        finally
        {
            _dialogOpen = false;
            Render();
        }
    }

    /// <summary>開啟設定視窗；開著時不處理熱鍵，避免設定按鍵時順手觸發。</summary>
    private void ShowDialogPaused(Form dialog)
    {
        _dialogOpen = true;
        try
        {
            using (dialog)
                dialog.ShowDialog(this);
        }
        finally
        {
            _dialogOpen = false;
            _respawn.ClearPresses();
            Render();
        }
    }

    // ───────────── 開始／暫停／重置 ─────────────

    private void OnGlobalKey(Keys key)
    {
        if (_dialogOpen)
            return;
        if (key == _settings.StartKey) ToggleStart();
        else if (key == _settings.ResetKey) ResetSession();
        else if (_settings.ShowRespawn && _respawn.HandleKey(key)) Render();
    }

    private void ToggleStart()
    {
        var now = DateTime.Now;
        if (_session.State == SessionState.Running)
        {
            _session.Pause(now);
            _nextRead = DateTime.MaxValue;
            _misses = 0;
        }
        else
        {
            _session.Start(now);
            _nextRead = now; // 馬上讀一次當起點
        }
        Render();
    }

    private void ResetSession()
    {
        _session.Reset();
        _misses = 0;
        _nextRead = DateTime.MaxValue;
        _error = null;
        Render();
    }

    private void OnTick()
    {
        if (_session.State == SessionState.Running && !_reading && DateTime.Now >= _nextRead)
            _ = ReadOnceAsync();
        Render();
    }

    private async Task ReadOnceAsync()
    {
        if (_reading)
            return;
        if (_source is null)
        {
            _error = "請先在右鍵選單選擇擷取視窗";
            _nextRead = _session.State == SessionState.Running ? DateTime.Now.AddSeconds(_settings.IntervalSeconds) : DateTime.MaxValue;
            Render();
            return;
        }

        _reading = true;
        Render();
        bool retrySoon = false;
        try
        {
            var outcome = await _reader.ReadAsync(_source.Handle);
            if (IsDisposed) return;
            string? failure = outcome.Reading is { } reading
                ? (_session.Add(reading) ? null : "讀到的等級不合理，已略過")
                : outcome.Error;

            if (failure is null)
            {
                _misses = 0;
                _error = null;
            }
            else if (!outcome.CanRetry)
            {
                _misses = MissesBeforeError; // 擷取失敗：重讀也沒用，直接提示
                _error = failure;
            }
            else if (++_misses < MissesBeforeError)
            {
                retrySoon = true; // 先不提示，1 秒後重讀
            }
            else
            {
                _error = failure;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ArgumentException)
        {
            _error = $"辨識發生錯誤：{ex.Message}";
        }
        finally
        {
            _reading = false;
            // 間隔從這次讀完開始算，辨識較慢時也不會一次接一次；已提示錯誤後恢復正常間隔，不會每秒一直重讀
            var delay = retrySoon ? RetryDelay : TimeSpan.FromSeconds(_settings.IntervalSeconds);
            _nextRead = _session.State == SessionState.Running ? DateTime.Now + delay : DateTime.MaxValue;
            if (!IsDisposed) Render();
        }
    }

    // ───────────── 顯示 ─────────────

    private void Render()
    {
        var now = DateTime.Now;
        var s = _session;
        string start = KeyNames.Format(_settings.StartKey), reset = KeyNames.Format(_settings.ResetKey);

        string headline = s.PerHour is double ph ? $"{Compact(ph)}/h" : "--/h";
        string sub = s.State switch
        {
            SessionState.Idle => $"按 {start} 開始　{reset} 重置",
            _ when s.PercentPerHour is double pct => $"每小時 {pct:0.00}%",
            SessionState.Paused => $"已暫停，按 {start} 繼續",
            _ => "等待第二次讀值…",
        };

        string gained = s.HasBaseline || s.State == SessionState.Paused
            ? Compact(s.Gained) + (s.Last is { } l && ExpTable.ToNext(l.Level) > 0 ? $"（{s.Gained * 100.0 / ExpTable.ToNext(l.Level):0.00}%）" : "")
            : "--";
        var rows = new List<(string, string)>
        {
            ("已獲得", gained),
            ("計時", FormatClock(s.Elapsed(now))),
            ("預估升級", s.TimeToLevel is { } ttl ? FormatDuration(ttl) : "--"),
        };

        string status;
        bool isError = false;
        if (_reading)
        {
            status = "讀取中…";
        }
        else if (_error is not null)
        {
            status = _error;
            isError = true;
        }
        else if (_source is null)
        {
            status = "右鍵 → 選擇擷取視窗";
            isError = true;
        }
        else
        {
            string level = s.Last is { } last && s.CurrentPercent is double cp ? $"Lv.{last.Level}　{cp:0.00}%" : "";
            string next = s.State == SessionState.Running && _nextRead != DateTime.MaxValue
                ? $"{Math.Max(0, (int)Math.Ceiling((_nextRead - now).TotalSeconds))} 秒後更新" : "";
            status = string.Join("　·　", new[] { level, next }.Where(t => t.Length > 0));
            if (status.Length == 0)
                status = $"來源：{_source.ProcessName}";
        }

        _view.Display(new TrackerDisplay(headline, sub, rows, status, isError, s.State == SessionState.Running,
            _settings.ShowRespawn ? RespawnStripNow() : null));
    }

    /// <summary>經驗數字：萬、億為單位。</summary>
    public static string Compact(double v)
    {
        double a = Math.Abs(v);
        return a switch
        {
            < 10_000 => v.ToString("N0"),
            < 100_000_000 => $"{v / 10_000:0.#}萬",
            _ => $"{v / 100_000_000:0.##}億",
        };
    }

    private static string FormatClock(TimeSpan t) => $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";

    private static string FormatDuration(TimeSpan t) => t.TotalHours >= 1
        ? $"{(int)t.TotalHours} 小時 {t.Minutes} 分"
        : $"{t.Minutes} 分 {t.Seconds} 秒";

    private RespawnStrip RespawnStripNow()
    {
        var state = _respawn.State;
        var (digits, caption) = _respawn.Describe();
        // 經驗效率的開始／重置鍵優先；設到同一個鍵時生怪倒數不會動，提醒使用者改
        if (_respawn.Uses(_settings.StartKey) || _respawn.Uses(_settings.ResetKey))
            caption = "熱鍵和經驗效率重複，請改按鍵設定";
        return new RespawnStrip(digits, caption, state.Fraction, state.IsWarning, state.Phase == RespawnPhase.Idle);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _settings.WindowX = Location.X;
        _settings.WindowY = Location.Y;
        _settings.Save();
        _hook?.Dispose();
        _tick.Dispose();
        base.OnFormClosing(e);
    }
}
