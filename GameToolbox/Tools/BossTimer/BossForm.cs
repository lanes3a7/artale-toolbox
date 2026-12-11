using System.Diagnostics;
using System.Runtime.InteropServices;

using GameToolbox.Common;
using GameToolbox.Platform;
using GameToolbox.Tools.RespawnTimer;

namespace GameToolbox.Tools.BossTimer;

/// <summary>
/// BOSS 技能冷卻計時浮窗：最多五個倒數器（每個對應一個技能），各自有重置鍵。
/// 看到 BOSS 放技能時按重置鍵，從冷卻秒數重新倒數；勾了自動循環的倒數器時間到會自動重來。
/// 浮窗高度隨啟用的倒數器數量變化。左鍵拖曳移動，右鍵開選單。
/// </summary>
public sealed class BossForm : Form
{
    private readonly BossSettings _settings = BossSettings.Load();
    private readonly long?[] _startedAt = new long?[BossSettings.MaxSlots]; // Stopwatch 時間戳；null = 尚未開始
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 100 };
    private readonly BossView _view = new() { Dock = DockStyle.Fill };
    private readonly ToolStripMenuItem _themeMenu = new("外觀");
    private readonly ToolStripMenuItem _presetMenu = new("套用方案");
    private readonly ToolStripMenuItem _resetMenu = new("立即重置");
    private readonly BackToMenuButton _backButton = new(BackButtonLook.Adventure);
    private KeyboardHook? _hook;
    private bool _dialogOpen;
    private Point _dragStart;

    public BossForm()
    {
        Icon = AppShell.AppIcon;
        Text = "BOSS 技能計時";
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);
        Location = _settings.WindowX is int x && _settings.WindowY is int y
            ? new Point(x, y)
            : new Point(Screen.PrimaryScreen!.WorkingArea.Right - 260, 220);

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
            MessageBox.Show($"{ex.Message}\n熱鍵將無法使用，只能從右鍵選單手動重置。", "BOSS 技能計時");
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
        UpdateSize();
        PlaceBackButton(_view.Theme);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("設定…", null, (_, _) => ShowDialogPaused(new BossSettingsForm(_settings)));
        menu.Items.Add(_presetMenu);
        _presetMenu.DropDownItems.Add("(無)");
        _presetMenu.DropDownOpening += (_, _) => BuildPresetItems();
        menu.Items.Add(_resetMenu);
        _resetMenu.DropDownItems.Add("(無)");
        _resetMenu.DropDownOpening += (_, _) => BuildResetItems();
        menu.Items.Add("全部停止", null, (_, _) => { Array.Clear(_startedAt); Render(); });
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

    private void BuildPresetItems()
    {
        _presetMenu.DropDownItems.Clear();
        foreach (var preset in _settings.Presets)
        {
            var p = preset;
            _presetMenu.DropDownItems.Add(new ToolStripMenuItem(p.Summary, null, (_, _) =>
            {
                _settings.ApplyPreset(p);
                SettingsChanged();
            }) { Checked = p.Name == _settings.ActivePreset });
        }
    }

    private void BuildResetItems()
    {
        _resetMenu.DropDownItems.Clear();
        for (int i = 0; i < BossSettings.MaxSlots; i++)
        {
            if (!_settings.Slots[i].Enabled)
                continue;
            int index = i;
            _resetMenu.DropDownItems.Add(_settings.Slots[i].Name, null, (_, _) => Restart(index));
        }
        if (_resetMenu.DropDownItems.Count == 0)
            _resetMenu.DropDownItems.Add(new ToolStripMenuItem("（沒有啟用的倒數器）") { Enabled = false });
    }

    private void ApplyTheme(Theme theme)
    {
        _view.Theme = theme;
        PlaceBackButton(theme);
        BackColor = theme.Background;
        UpdateSize();
        foreach (ToolStripMenuItem item in _themeMenu.DropDownItems)
            item.Checked = ReferenceEquals(item.Tag, theme);
        ApplyCorners();
        Render();
    }

    /// <summary>浮窗高度依啟用的倒數器數量調整。</summary>
    private void UpdateSize() =>
        ClientSize = LogicalToDeviceUnits(BossView.SizeFor(_view.Theme, _settings.Slots.Count(s => s.Enabled)));

    /// <summary>設定或方案改變後：停用的倒數器停止，視窗大小重算。</summary>
    private void SettingsChanged()
    {
        for (int i = 0; i < BossSettings.MaxSlots; i++)
            if (!_settings.Slots[i].Enabled)
                _startedAt[i] = null;
        UpdateSize();
        Render();
    }

    private void PlaceBackButton(Theme theme)
    {
        var look = theme.Style == ThemeStyle.Adventure ? BackButtonLook.Adventure : BackButtonLook.Minimal;
        _backButton.Look = look;
        _backButton.Size = LogicalToDeviceUnits(BackToMenuButton.LogicalSizeFor(look));
        int offset = look == BackButtonLook.Adventure ? 10 : 5;
        _backButton.Location = new Point(LogicalToDeviceUnits(offset), LogicalToDeviceUnits(offset));
    }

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
            SettingsChanged();
        }
    }

    private void OnGlobalKey(Keys key)
    {
        if (_dialogOpen)
            return;
        bool hit = false;
        for (int i = 0; i < BossSettings.MaxSlots; i++)
        {
            if (_settings.Slots[i].Enabled && _settings.Keys[i] == key)
            {
                _startedAt[i] = Stopwatch.GetTimestamp();
                hit = true;
            }
        }
        if (hit)
            Render();
    }

    private void Restart(int index)
    {
        _startedAt[index] = Stopwatch.GetTimestamp();
        Render();
    }

    private void Render()
    {
        var rows = new List<BossRow>();
        for (int i = 0; i < BossSettings.MaxSlots; i++)
        {
            var slot = _settings.Slots[i];
            if (!slot.Enabled)
                continue;
            string key = KeyNames.Format(_settings.Keys[i]);
            if (_startedAt[i] is not long start)
            {
                rows.Add(new BossRow(slot.Name, $"按 {key} 開始", Format(slot.Seconds), 0, BossRowState.Idle));
                continue;
            }
            double elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
            string hint = slot.Loop ? $"循環・{key} 重置" : $"按 {key} 重置";
            if (slot.Loop && elapsed >= slot.Seconds)
            {
                // 自動循環：每輪結束後從頭再倒數，剛結束的前幾秒顯示「施放!」
                double phase = elapsed % slot.Seconds;
                if (phase < LoopFlashSeconds(slot.Seconds))
                {
                    rows.Add(new BossRow(slot.Name, hint, "施放!", 1, BossRowState.Due));
                    continue;
                }
                elapsed = phase;
            }
            double remaining = slot.Seconds - elapsed;
            if (remaining <= 0)
            {
                rows.Add(new BossRow(slot.Name, $"冷卻好了 {Format(-remaining)}", "施放!", 1, BossRowState.Due));
                continue;
            }
            var state = remaining <= _settings.WarnSeconds ? BossRowState.Warning : BossRowState.Running;
            rows.Add(new BossRow(slot.Name, hint, Format(Math.Ceiling(remaining)), remaining / slot.Seconds, state));
        }
        _view.Display(rows);
    }

    /// <summary>自動循環時，每輪結束後「施放!」停留的秒數（冷卻很短時縮短，避免看不到倒數）。</summary>
    private static double LoopFlashSeconds(int cooldown) => Math.Min(2.0, cooldown / 3.0);

    /// <summary>秒數顯示成 m:ss，超過一小時顯示 h:mm:ss。</summary>
    private static string Format(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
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
