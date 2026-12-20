using System.Diagnostics;

using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.RespawnTimer;

namespace ArtaleToolbox.Tools.BossTimer;

/// <summary>
/// BOSS 技能冷卻計時浮窗：最多十個倒數器（每個對應一個技能），各自有重置鍵。
/// 看到 BOSS 放技能時按重置鍵，從冷卻秒數重新倒數；勾了自動循環的倒數器時間到會自動重來。
/// 浮窗高度隨啟用的倒數器數量變化。左鍵拖曳移動，右鍵開選單。
/// </summary>
public sealed class BossForm : FloatingToolForm
{
    private readonly BossSettings _settings;
    private readonly long?[] _startedAt = new long?[BossSettings.MaxSlots]; // Stopwatch 時間戳；null = 尚未開始
    private readonly (long Start, long Cycle)?[] _announced = new (long, long)?[BossSettings.MaxSlots]; // 已唸過的那一輪
    private readonly BossView _view = new();
    private readonly ToolStripMenuItem _resetMenu = new("立即重置");

    public BossForm() : this(BossSettings.Load()) { }

    private BossForm(BossSettings settings) : base("BOSS 技能計時", settings, new Point(260, 220))
    {
        _settings = settings;
        Host(_view, BuildMenu());
        ApplyTheme(Theme.FromId(settings.Theme));
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("設定…", null, (_, _) => ShowDialogPaused(new BossSettingsForm(_settings)));
        menu.Items.Add(PresetMenu.Create(() => _settings.Presets, () => _settings.ActivePreset,
            p => { _settings.ApplyPreset(p); SettingsChanged(); }));
        menu.Items.Add(_resetMenu);
        _resetMenu.DropDownItems.Add("(無)"); // 佔位，讓子選單箭頭出現
        _resetMenu.DropDownOpening += (_, _) => BuildResetItems();
        menu.Items.Add("全部停止", null, (_, _) => { Array.Clear(_startedAt); Render(); });
        menu.Items.Add(new ToolStripSeparator());
        AddCommonItems(menu, ThemeMenu(Theme.All, t => t.Id, t => t.Name, () => _view.Theme, ApplyTheme));
        return menu;
    }

    private void BuildResetItems()
    {
        _resetMenu.DropDownItems.Clear();
        for (int i = 0; i < _settings.Slots.Count; i++)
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
        ApplyLook(theme.Style == ThemeStyle.Adventure, theme.RoundedCorners, theme.Background, CurrentSize());
        Render();
    }

    /// <summary>浮窗大小依啟用的倒數器數量。</summary>
    private Size CurrentSize() => BossView.SizeFor(_view.Theme, _settings.Slots.Count(s => s.Enabled));

    /// <summary>設定或方案改變後：停用的倒數器停止，視窗大小重算。</summary>
    private void SettingsChanged()
    {
        for (int i = 0; i < BossSettings.MaxSlots; i++)
            if (i >= _settings.Slots.Count || !_settings.Slots[i].Enabled)
                _startedAt[i] = null; // 停用或被拿掉的倒數器
        SetLogicalSize(CurrentSize());
        Render();
    }

    protected override void OnDialogClosed() => SettingsChanged();

    protected override void OnHotkey(Keys key)
    {
        bool hit = false;
        for (int i = 0; i < _settings.Slots.Count; i++)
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

    protected override void OnTick() => Render();

    private void Restart(int index)
    {
        _startedAt[index] = Stopwatch.GetTimestamp();
        Render();
    }

    private void Render()
    {
        var rows = new List<BossRow>();
        bool counting = false;
        for (int i = 0; i < _settings.Slots.Count; i++)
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
            long cycle = slot.Loop ? (long)(elapsed / slot.Seconds) : 0;
            if (slot.Loop)
                elapsed %= slot.Seconds; // 自動循環：時間到直接從頭再倒數
            double remaining = slot.Seconds - elapsed;
            if (remaining <= 0)
            {
                rows.Add(new BossRow(slot.Name, $"冷卻好了 {Format(-remaining)}", "施放!", 1, BossRowState.Due));
                continue;
            }
            counting = true;
            var state = remaining <= _settings.WarnSeconds ? BossRowState.Warning : BossRowState.Running;
            if (state == BossRowState.Warning)
                Announce(i, start, cycle, slot, remaining);
            rows.Add(new BossRow(slot.Name, hint, Format(Math.Ceiling(remaining)), remaining / slot.Seconds, state));
        }
        _view.Display(rows);
        // 有倒數器在倒數時才頻繁更新；全部閒置或已冷卻好時只需每秒更新文字
        TickInterval = counting ? FastTick : SlowTick;
    }

    /// <summary>轉紅時唸「X秒後名稱」，每一輪倒數只唸一次（重置或循環到下一輪才會再唸）。</summary>
    private void Announce(int index, long start, long cycle, BossSlot slot, double remaining)
    {
        if (_announced[index] == (start, cycle))
            return;
        _announced[index] = (start, cycle);
        if (slot.Voice)
            VoiceAnnouncer.Speak($"{Math.Ceiling(remaining):0}秒後{slot.SpokenName}");
    }

    /// <summary>秒數顯示成 m:ss，超過一小時顯示 h:mm:ss。</summary>
    private static string Format(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }
}
