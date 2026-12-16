using System.Text.Json;

namespace ArtaleToolbox.Common.GameScan;

/// <summary>辨識結果要顯示的訊息。</summary>
public sealed record ScanMessage(string Text, bool IsError);

/// <summary>
/// 「讀取遊戲數值」列：選遊戲視窗 → 按「擷取並辨識」→ 擷取整個遊戲畫面並找出角色資料視窗的數值。
/// 各工具用 <see cref="Fields"/> 指定要讀的欄位，用 <see cref="Apply"/> 把結果填進自己的欄位並回傳要顯示的訊息。
/// 選過的遊戲視窗由所有工具共用，存在 %AppData%\ArtaleToolbox\game-window.json。
/// </summary>
public sealed class GameScanBar : CreamPanel
{
    private readonly ComboBox _window = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, DropDownWidth = 420 };
    private readonly Button _refresh = new() { Text = "↻", Width = 32, Height = 28 };
    private readonly Button _scan = new() { Text = "📷 擷取並辨識", AutoSize = true };
    private readonly Label _status = new()
    {
        AutoSize = true,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 9),
        Margin = new Padding(3, 2, 3, 0),
    };

    /// <summary>按下按鈕時要讀的欄位。</summary>
    public Func<IReadOnlyCollection<StatField>> Fields { get; set; } = () => Array.Empty<StatField>();

    /// <summary>等級經驗值表；有給才會從畫面下方狀態列讀等級與經驗值（見 <see cref="StatScanner.ScanAsync"/>）。</summary>
    public Func<int, long>? ExpToNext { get; set; }

    /// <summary>
    /// 先試的快速讀法（例如只讀右下角經驗值條）；回傳 null 才改用 <see cref="StatScanner.ScanAsync"/> 整張圖辨識。
    /// </summary>
    public Func<Bitmap, Task<ScanResult?>>? ReadFirst { get; set; }

    /// <summary>辨識完成時呼叫（在 UI 執行緒）：填入欄位並回傳要顯示的訊息。</summary>
    public Func<ScanResult, ScanMessage> Apply { get; set; } = _ => new ScanMessage("", false);

    public GameScanBar(string idleHint, int statusMaxWidth)
    {
        AutoSize = true;
        Margin = new Padding(0, 0, 0, 10);
        Padding = new Padding(14, 8, 14, 8);
        _status.MaximumSize = new Size(statusMaxWidth, 0);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, BackColor = Color.Transparent };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        row.Controls.Add(new Label
        {
            Text = "讀取遊戲數值",
            AutoSize = true,
            ForeColor = Gfx.Brown,
            BackColor = Color.Transparent,
            Font = new Font("Microsoft JhengHei UI", 11, FontStyle.Bold),
            Margin = new Padding(2, 5, 10, 0),
        });
        foreach (Control c in new Control[] { _window, _refresh, _scan })
        {
            c.Margin = new Padding(3, 2, 3, 2);
            row.Controls.Add(c);
        }
        grid.Controls.Add(row);
        grid.Controls.Add(_status);
        Controls.Add(grid);

        var tip = new ToolTip();
        tip.SetToolTip(_refresh, "重新整理視窗清單");
        tip.SetToolTip(_scan, "擷取遊戲畫面並自動找出角色資料視窗的數值（只讀取畫面，不會操作遊戲）");

        _window.DropDown += (_, _) => RefreshWindows();
        _window.SelectionChangeCommitted += (_, _) => SavePreferredWindow();
        _refresh.Click += (_, _) => RefreshWindows();
        _scan.Click += (_, _) => OnScanClicked();

        RefreshWindows();
        if (OcrReader.IsAvailable)
        {
            ShowStatus(idleHint, false);
        }
        else
        {
            ShowStatus("這台電腦沒有可用的 OCR 辨識語言，無法讀取遊戲數值（設定 → 時間與語言 → 語言，新增繁體中文）。", true);
            _scan.Enabled = false;
        }
    }

    public void ShowStatus(string text, bool isError)
    {
        _status.Text = text;
        _status.ForeColor = isError ? Color.FromArgb(190, 80, 0) : Color.FromArgb(120, 95, 60);
    }

    // ───────────── 視窗清單 ─────────────

    /// <summary>重新列出視窗，保留目前選擇；沒有選擇時依上次選的視窗或名稱猜測遊戲視窗。</summary>
    private void RefreshWindows()
    {
        var current = _window.SelectedItem as WindowInfo;
        var preferred = WindowPrefs.Load();
        var windows = WindowCapture.ListWindows();
        _window.BeginUpdate();
        _window.Items.Clear();
        _window.Items.AddRange(windows.ToArray());
        _window.EndUpdate();

        var pick = windows.FirstOrDefault(w => current is not null && w.Handle == current.Handle)
            ?? windows.FirstOrDefault(w => w.Title == preferred.Title && w.ProcessName == preferred.Process)
            ?? windows.FirstOrDefault(w => w.ProcessName == preferred.Process)
            ?? windows.FirstOrDefault(LooksLikeGame);
        if (pick is not null)
            _window.SelectedItem = pick;
    }

    private void SavePreferredWindow()
    {
        if (_window.SelectedItem is WindowInfo w)
            new WindowPrefs { Title = w.Title, Process = w.ProcessName }.Save();
    }

    private static readonly string[] GameNames = { "Artale", "MapleStory", "楓之谷" };

    // 聊天、瀏覽器視窗的標題常帶有遊戲名稱（頻道名、網頁標題），不能當成遊戲
    private static readonly string[] NotGames = { "discord", "slack", "line", "chrome", "msedge", "firefox", "opera", "brave", "telegram", "explorer", "notepad" };

    /// <summary>猜測是否為遊戲視窗：程式名稱含遊戲名稱，或標題以遊戲名稱開頭（排除聊天軟體與瀏覽器）。</summary>
    internal static bool LooksLikeGame(WindowInfo w)
    {
        if (NotGames.Any(n => w.ProcessName.Contains(n, StringComparison.OrdinalIgnoreCase)))
            return false;
        return GameNames.Any(n => w.ProcessName.Contains(n, StringComparison.OrdinalIgnoreCase)
                               || w.Title.StartsWith(n, StringComparison.OrdinalIgnoreCase));
    }

    // ───────────── 擷取並辨識 ─────────────

    private async void OnScanClicked()
    {
        if (_window.SelectedItem is not WindowInfo win)
        {
            ShowStatus("請先選擇遊戲視窗。", true);
            return;
        }

        var fields = Fields();
        _scan.Enabled = false;
        ShowStatus("擷取遊戲畫面中…", false);
        try
        {
            string? error = null;
            using var shot = await Task.Run(() => WindowCapture.CaptureClient(win.Handle, out error));
            if (IsDisposed) return;
            if (shot is null)
            {
                ShowStatus(error ?? "擷取失敗。", true);
                return;
            }

            ShowStatus("辨識中…（通常幾秒；字很小時可能要十幾秒）", false);
            var result = (ReadFirst is null ? null : await ReadFirst(shot))
                         ?? await StatScanner.ScanAsync(shot, fields, ExpToNext);
            if (IsDisposed) return;
            var message = Apply(result);
            ShowStatus(message.Text, message.IsError);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            if (!IsDisposed) ShowStatus($"辨識發生錯誤：{ex.Message}", true);
        }
        finally
        {
            if (!IsDisposed) _scan.Enabled = true;
        }
    }

    /// <summary>
    /// 把已讀到與讀不到的欄位整理成訊息。found 為「名稱 數值」，missing 為讀不到的欄位名稱。
    /// </summary>
    public static ScanMessage Summarize(IReadOnlyList<string> found, IReadOnlyList<string> missing, string? missingHint = null)
    {
        string time = DateTime.Now.ToString("HH:mm:ss");
        if (found.Count == 0)
            return new ScanMessage($"{time} 找不到角色資料視窗的數值，請在遊戲中打開角色資料視窗後再試。", true);
        if (missing.Count == 0)
            return new ScanMessage($"✔ {time} 已填入：{string.Join("、", found)}", false);
        return new ScanMessage($"{time} 已填入：{string.Join("、", found)}；讀不到：{string.Join("、", missing)}{missingHint}", true);
    }

    /// <summary>上次選的遊戲視窗，所有工具共用。</summary>
    private sealed class WindowPrefs
    {
        public string? Title { get; set; }
        public string? Process { get; set; }

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArtaleToolbox", "game-window.json");

        public static WindowPrefs Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<WindowPrefs>(File.ReadAllText(FilePath)) ?? new WindowPrefs();
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // 讀不到就重新猜測遊戲視窗
            }
            return new WindowPrefs();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 記不住選擇不影響使用
            }
        }
    }
}
