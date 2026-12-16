using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>置頂的小型無邊框倒數視窗。左鍵拖曳移動，右鍵開選單。</summary>
public sealed class TimerForm : FloatingToolForm
{
    private readonly Settings _settings;
    private readonly RespawnCounter _counter;
    private readonly TimerView _view = new();

    public TimerForm() : this(Settings.Load()) { }

    private TimerForm(Settings settings) : base("重生計時器", settings, new Point(220, 40))
    {
        _settings = settings;
        _counter = new RespawnCounter(settings);
        Host(_view, BuildMenu());
        ApplyTheme(Theme.FromId(settings.Theme));
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("按鍵設定…", null, (_, _) => ShowDialogPaused(new KeySettingsForm(_settings)));
        menu.Items.Add("計時設定…", null, (_, _) => ShowDialogPaused(new SettingsForm(_settings)));
        menu.Items.Add(PresetMenu.Create(() => _settings.Presets, () => _settings.ActivePreset,
            p => { _settings.ApplyPreset(p); Render(); }));
        menu.Items.Add("立即重置", null, (_, _) => { _counter.Reset(); Render(); });
        menu.Items.Add("停止計時", null, (_, _) => { _counter.Stop(); Render(); });
        menu.Items.Add(new ToolStripSeparator());
        AddCommonItems(menu, ThemeMenu(Theme.All, t => t.Id, t => t.Name, () => _view.Theme, ApplyTheme));
        return menu;
    }

    private void ApplyTheme(Theme theme)
    {
        _view.Theme = theme;
        ApplyLook(theme.Style == ThemeStyle.Adventure, theme.RoundedCorners, theme.Background, theme.Size);
        Render();
    }

    protected override void OnDialogClosed()
    {
        _counter.ClearPresses();
        Render();
    }

    protected override void OnHotkey(Keys key)
    {
        if (_counter.HandleKey(key))
            Render();
    }

    protected override void OnTick() => Render();

    private void Render()
    {
        var state = _counter.State;
        var (digits, status) = _counter.Describe();
        _view.Display(state, digits, status);
        // 倒數中才需要頻繁更新（秒數與進度條）；沒在倒數時畫面不會變，放慢省資源
        TickInterval = state.Phase == RespawnPhase.Counting ? FastTick : SlowTick;
    }
}
