using System.Diagnostics;
using System.Runtime.InteropServices;

using GameToolbox.Common;
using GameToolbox.Platform;

namespace GameToolbox.Tools.RespawnTimer;

/// <summary>置頂的小型無邊框倒數視窗。左鍵拖曳移動，右鍵開選單。</summary>
public sealed class TimerForm : Form
{
    private readonly Settings _settings = Settings.Load();
    private readonly Stopwatch _stopwatch = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 30 };
    private readonly TimerView _view = new() { Dock = DockStyle.Fill };
    private readonly ToolStripMenuItem _themeMenu = new("外觀");
    private readonly BackToMenuButton _backButton = new(BackButtonLook.Adventure);
    private int _doubleCount; // 「連按重置」鍵目前累積的次數，任何重置都會歸零
    private KeyboardHook? _hook;
    private bool _dialogOpen;
    private Point _dragStart;

    public TimerForm()
    {
        Icon = GameToolbox.Platform.AppShell.AppIcon;
        Text = "重生計時器";
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        Location = _settings.WindowX is int x && _settings.WindowY is int y
            ? new Point(x, y)
            : new Point(Screen.PrimaryScreen!.WorkingArea.Right - 220, 40);

        _view.Controls.Add(_backButton);
        Controls.Add(_view);
        _view.MouseDown += OnDragStart;
        _view.MouseMove += OnDragMove;

        ContextMenuStrip = BuildMenu();
        _view.ContextMenuStrip = ContextMenuStrip;

        ApplyTheme(Theme.FromId(_settings.Theme));

        _uiTimer.Tick += (_, _) => Render();
        _uiTimer.Start();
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
            MessageBox.Show($"{ex.Message}\n熱鍵將無法使用，只能從右鍵選單手動重置。", "重生計時器");
        }
        Render();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyCorners();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ClientSize = LogicalToDeviceUnits(_view.Theme.Size);
        PlaceBackButton(_view.Theme);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("按鍵設定…", null, (_, _) => ShowDialogPaused(new KeySettingsForm(_settings)));
        menu.Items.Add("計時設定…", null, (_, _) => ShowDialogPaused(new SettingsForm(_settings)));
        menu.Items.Add("立即重置", null, (_, _) => Reset());
        menu.Items.Add("停止計時", null, (_, _) => { _stopwatch.Reset(); Render(); });
        menu.Items.Add(new ToolStripSeparator());

        foreach (var theme in Theme.All)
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
        return menu;
    }

    private void ApplyTheme(Theme theme)
    {
        _view.Theme = theme;
        PlaceBackButton(theme);
        BackColor = theme.Background;
        ClientSize = LogicalToDeviceUnits(theme.Size);
        foreach (ToolStripMenuItem item in _themeMenu.DropDownItems)
            item.Checked = ReferenceEquals(item.Tag, theme);
        ApplyCorners();
        Render();
    }

    /// <summary>左上角的回目錄按鈕：一般風格放在木框內側，極簡風格貼齊角落。</summary>
    private void PlaceBackButton(Theme theme)
    {
        var look = theme.Style == ThemeStyle.Adventure ? BackButtonLook.Adventure : BackButtonLook.Minimal;
        _backButton.Look = look;
        _backButton.Size = LogicalToDeviceUnits(BackToMenuButton.LogicalSizeFor(look));
        int offset = look == BackButtonLook.Adventure ? 10 : 5;
        _backButton.Location = new Point(LogicalToDeviceUnits(offset), LogicalToDeviceUnits(offset));
    }

    // Windows 11 起可讓無邊框視窗也有系統繪製的平滑圓角；Windows 10 不支援，呼叫失敗就維持直角。
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_DONOTROUND = 1, DWMWCP_ROUND = 2;

    private void ApplyCorners()
    {
        if (!IsHandleCreated)
            return;
        int pref = _view.Theme.RoundedCorners ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
        DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
    }

    /// <summary>開啟設定視窗；開著時不處理熱鍵，避免設定按鍵時順手觸發重置。</summary>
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
            _doubleCount = 0;
            Render();
        }
    }

    private void OnGlobalKey(Keys key)
    {
        if (_dialogOpen)
            return;

        if (_settings.SingleResetEnabled && key == _settings.ResetKey)
        {
            Reset();
            return;
        }

        if (_settings.DoubleResetEnabled && key == _settings.DoubleResetKey && ++_doubleCount >= _settings.PressCount)
            Reset();
    }

    private void Reset()
    {
        _doubleCount = 0;
        _stopwatch.Restart();
        Render();
    }

    private void Render()
    {
        double? elapsed = _stopwatch.IsRunning ? _stopwatch.Elapsed.TotalSeconds : null;
        var state = RespawnClock.Compute(elapsed, _settings);

        var (digits, status) = state.Phase switch
        {
            RespawnPhase.Idle => ("--", IdleHint()),
            RespawnPhase.Counting => (Math.Ceiling(state.Remaining).ToString("0"),
                                      $"第{StageName(state.Stage)}次重生（{state.Target:0} 秒）"),
            _ => ("0", "已重生，請按重置"),
        };
        _view.Display(state, digits, status);
    }

    private static string StageName(int stage) => stage switch { 1 => "一", 2 => "二", 3 => "三", _ => stage.ToString() };

    private string IdleHint()
    {
        var ways = new List<string>();
        if (_settings.SingleResetEnabled) ways.Add($"按 {KeyNames.Format(_settings.ResetKey)}");
        if (_settings.DoubleResetEnabled) ways.Add($"按 {_settings.PressCount} 下 {KeyNames.Format(_settings.DoubleResetKey)}");
        return ways.Count == 0 ? "右鍵選單 → 立即重置" : string.Join(" 或 ", ways) + " 開始";
    }

    private void OnDragStart(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            _dragStart = e.Location;
    }

    private void OnDragMove(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _settings.WindowX = Location.X;
        _settings.WindowY = Location.Y;
        _settings.Save();
        _hook?.Dispose();
        _uiTimer.Dispose();
        base.OnFormClosing(e);
    }
}
