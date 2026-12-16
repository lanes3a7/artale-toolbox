using System.Runtime.InteropServices;

using ArtaleToolbox.Common;

namespace ArtaleToolbox.Platform;

/// <summary>浮窗類工具共用的設定欄位（外觀、透明度、視窗位置）。</summary>
public interface IFloatingSettings
{
    string Theme { get; set; }
    double Opacity { get; set; }
    int? WindowX { get; set; }
    int? WindowY { get; set; }
    void Save();
}

/// <summary>
/// 置頂無邊框浮窗的共用部分：左鍵拖曳、右鍵選單（外觀／透明度／回目錄／結束）、回目錄按鈕、
/// Windows 11 圓角、全域熱鍵、開設定視窗時暫停熱鍵、關閉時記住位置，以及依狀態調整更新頻率的計時器。
/// <para>子類別在建構子呼叫 <see cref="Host"/> 放入畫面與選單，並覆寫 <see cref="OnHotkey"/>、<see cref="OnTick"/>。</para>
/// </summary>
public abstract class FloatingToolForm : Form
{
    /// <summary>有東西在動（倒數中）時的更新間隔。</summary>
    protected const int FastTick = 100;
    /// <summary>靜止時的更新間隔：畫面幾乎不變，少醒來省電。</summary>
    protected const int SlowTick = 500;

    private readonly IFloatingSettings _settings;
    private readonly string _title;
    private readonly bool _excludeFromCapture;
    private readonly BackToMenuButton _backButton = new(BackButtonLook.Adventure);
    private readonly System.Windows.Forms.Timer _ticker = new() { Interval = SlowTick };
    private KeyboardHook? _hook;
    private Point _dragStart;
    private Size _logicalSize;
    private bool _rounded;

    /// <param name="defaultOffset">沒有記住位置時，距離螢幕工作區右上角的位置。</param>
    /// <param name="excludeFromCapture">不出現在螢幕擷取裡（經驗效率：避免截到自己蓋住的狀態列）。</param>
    protected FloatingToolForm(string title, IFloatingSettings settings, Point defaultOffset, bool excludeFromCapture = false)
    {
        _settings = settings;
        _title = title;
        _excludeFromCapture = excludeFromCapture;
        Icon = AppShell.AppIcon;
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.Manual;
        Opacity = Math.Clamp(settings.Opacity, 0.3, 1.0);
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = settings.WindowX is int x && settings.WindowY is int y
            ? new Point(x, y)
            : new Point(area.Right - defaultOffset.X, area.Top + defaultOffset.Y);
        _ticker.Tick += (_, _) => OnTick();
    }

    /// <summary>設定視窗開著時為 true（不處理熱鍵）。</summary>
    protected bool DialogOpen { get; private set; }

    /// <summary>計時器間隔（毫秒），沒變時不重設。</summary>
    protected int TickInterval
    {
        get => _ticker.Interval;
        set
        {
            if (_ticker.Interval != value)
                _ticker.Interval = value;
        }
    }

    /// <summary>放入畫面（填滿視窗）與右鍵選單，並開始計時。</summary>
    protected void Host(Control view, ContextMenuStrip menu)
    {
        view.Dock = DockStyle.Fill;
        view.Controls.Add(_backButton);
        Controls.Add(view);
        view.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) _dragStart = e.Location; };
        view.MouseMove += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y);
        };
        ContextMenuStrip = menu;
        view.ContextMenuStrip = menu;
        _ticker.Start();
    }

    /// <summary>套用外觀：背景色、圓角、回目錄按鈕樣式與視窗大小（邏輯像素，依 DPI 放大）。</summary>
    protected void ApplyLook(bool adventure, bool rounded, Color background, Size logicalSize)
    {
        var look = adventure ? BackButtonLook.Adventure : BackButtonLook.Minimal;
        _backButton.Look = look;
        _backButton.Size = LogicalToDeviceUnits(BackToMenuButton.LogicalSizeFor(look));
        int offset = LogicalToDeviceUnits(adventure ? 10 : 5);
        _backButton.Location = new Point(offset, offset);
        BackColor = background;
        _rounded = rounded;
        ApplyCorners();
        SetLogicalSize(logicalSize);
    }

    /// <summary>改變視窗大小（邏輯像素），例如顯示的列數變了。</summary>
    protected void SetLogicalSize(Size logicalSize)
    {
        _logicalSize = logicalSize;
        ClientSize = LogicalToDeviceUnits(logicalSize);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        _backButton.Size = LogicalToDeviceUnits(BackToMenuButton.LogicalSizeFor(_backButton.Look));
        int offset = LogicalToDeviceUnits(_backButton.Look == BackButtonLook.Adventure ? 10 : 5);
        _backButton.Location = new Point(offset, offset);
        ClientSize = LogicalToDeviceUnits(_logicalSize);
    }

    // ───────────── 選單 ─────────────

    /// <summary>「外觀」子選單：點選後套用並記住，展開時勾選目前的外觀。</summary>
    protected ToolStripMenuItem ThemeMenu<T>(IEnumerable<T> themes, Func<T, string> id, Func<T, string> name, Func<T> current, Action<T> apply)
    {
        var menu = new ToolStripMenuItem("外觀");
        foreach (var theme in themes)
        {
            var t = theme;
            menu.DropDownItems.Add(new ToolStripMenuItem(name(t), null, (_, _) =>
            {
                apply(t);
                _settings.Theme = id(t);
                _settings.Save();
            }) { Tag = t });
        }
        menu.DropDownOpening += (_, _) =>
        {
            var now = current();
            foreach (ToolStripMenuItem item in menu.DropDownItems)
                item.Checked = Equals(item.Tag, now);
        };
        return menu;
    }

    /// <summary>選單最後的共用項目：外觀、透明度、回到工具目錄、結束程式。</summary>
    protected void AddCommonItems(ContextMenuStrip menu, ToolStripMenuItem themeMenu)
    {
        menu.Items.Add(themeMenu);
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
    }

    // ───────────── 對話框與熱鍵 ─────────────

    /// <summary>開啟（並在關閉後釋放）設定視窗；開著時不處理熱鍵，避免設定按鍵時順手觸發。</summary>
    protected DialogResult ShowDialogPaused(Form dialog)
    {
        DialogOpen = true;
        try
        {
            using (dialog)
                return dialog.ShowDialog(this);
        }
        finally
        {
            DialogOpen = false;
            OnDialogClosed();
        }
    }

    /// <summary>設定視窗關閉後（不論確定或取消）。</summary>
    protected virtual void OnDialogClosed() { }

    /// <summary>全域按鍵（設定視窗開著時不會呼叫）。</summary>
    protected abstract void OnHotkey(Keys key);

    /// <summary>計時器觸發時更新畫面；子類別可在這裡用 <see cref="TickInterval"/> 調整頻率。</summary>
    protected abstract void OnTick();

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            _hook = new KeyboardHook();
            _hook.KeyPressed += key =>
            {
                if (!DialogOpen)
                    OnHotkey(key);
            };
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{ex.Message}\n熱鍵將無法使用，只能從右鍵選單操作。", _title);
        }
        OnTick();
    }

    // ───────────── 視窗外框 ─────────────

    // 不出現在螢幕擷取裡（Windows 10 2004 起支援）
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    // Windows 11 起可讓無邊框視窗也有系統繪製的平滑圓角；Windows 10 不支援，呼叫失敗就維持直角
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1, DWMWCP_ROUND = 2;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_excludeFromCapture)
            SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE);
        ApplyCorners();
    }

    private void ApplyCorners()
    {
        if (!IsHandleCreated)
            return;
        int pref = _rounded ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
        DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _settings.WindowX = Location.X;
        _settings.WindowY = Location.Y;
        _settings.Save();
        _hook?.Dispose();
        _ticker.Dispose();
        base.OnFormClosing(e);
    }
}
