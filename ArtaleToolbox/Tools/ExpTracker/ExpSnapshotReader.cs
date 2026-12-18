using ArtaleToolbox.Common;
using ArtaleToolbox.Common.GameScan;
using ArtaleToolbox.Tools.ExpCalculator;

namespace ArtaleToolbox.Tools.ExpTracker;

/// <summary>讀一次的結果：成功時有讀值，失敗時有原因。</summary>
/// <param name="CanRetry">
/// 失敗時馬上重讀有沒有機會成功：畫面一時被擋住、讀錯可以；視窗關掉或最小化（擷取失敗）重讀也沒用。
/// </param>
public sealed record ReadOutcome(ExpReading? Reading, string? Error, bool CanRetry = true);

/// <summary>
/// 擷取來源視窗並讀出等級與經驗值。
/// <para>電腦版（目前使用）：直接讀遊戲畫面下方狀態列右側（右下）的 EXP，見 <see cref="PcHudReader"/>。</para>
/// <para>
/// 手機版（擷取 Discord 分享的畫面，暫時停用，見 <see cref="MobileEnabled"/>）：第一次辨識整個畫面，
/// 成功後記住狀態列的位置（以視窗大小的比例），之後只辨識那附近；讀不到再改回辨識整個畫面。
/// </para>
/// </summary>
public sealed class ExpSnapshotReader
{
    /// <summary>手機版暫時停用，改做電腦版；要開回來改成 true（選窗提示與預設來源也會跟著改）。</summary>
    public const bool MobileEnabled = false;

    private static readonly StatField[] Fields = { StatField.Level, StatField.Exp };
    private RectangleF? _hudArea; // 手機版：以截圖寬高的比例記錄
    private PcHudValue? _lastPc;  // 電腦版：上一次讀值，幫助判斷等級

    /// <summary>忘記記住的位置與上次讀值（換了來源視窗時）。</summary>
    public void ForgetPosition()
    {
        _hudArea = null;
        _lastPc = null;
        PcHudReader.ForgetPosition();
    }

    /// <summary>忘記上次讀值（重置時），位置照樣記住。</summary>
    public void ForgetLastReading() => _lastPc = null;

    /// <summary>
    /// 整段（擷取＋辨識）都在背景執行緒做：讀不到時會試很多倍率與 OCR，放在畫面執行緒上浮窗會停住。
    /// 呼叫端一次只讀一張（TrackerForm 的 _reading），所以這裡與 PcHudReader 記住的狀態不會同時被改。
    /// </summary>
    public Task<ReadOutcome> ReadAsync(IntPtr window) => Task.Run(() => ReadCoreAsync(window));

    private async Task<ReadOutcome> ReadCoreAsync(IntPtr window)
    {
        using var shot = WindowCapture.CaptureClient(window, out string? error);
        if (shot is null)
            return new ReadOutcome(null, error ?? "擷取失敗", CanRetry: false);
        var time = DateTime.Now;
#pragma warning disable CS0162 // MobileEnabled 是常數，其中一邊永遠不會執行
        return MobileEnabled ? await ReadMobileAsync(shot, time) : await ReadPcAsync(shot, time);
#pragma warning restore CS0162
    }

    private async Task<ReadOutcome> ReadPcAsync(Bitmap shot, DateTime time)
    {
        if (await PcHudReader.ReadAsync(shot, _lastPc) is not { } value)
            return new ReadOutcome(null, "讀不到右下的 EXP");
        _lastPc = value;
        return new ReadOutcome(new ExpReading(time, value.Level, value.Exp), null);
    }

    private async Task<ReadOutcome> ReadMobileAsync(Bitmap shot, DateTime time)
    {
        if (_hudArea is { } area)
        {
            var crop = Rectangle.Round(new RectangleF(area.X * shot.Width, area.Y * shot.Height, area.Width * shot.Width, area.Height * shot.Height));
            crop.Intersect(new Rectangle(Point.Empty, shot.Size));
            if (crop.Width > 20 && crop.Height > 10)
            {
                using var part = OcrReader.Crop(shot, crop);
                var r = await StatScanner.ScanAsync(part, Fields, ExpTable.ToNext);
                if (r.Level is int lv && r.Exp is long exp)
                    return new ReadOutcome(new ExpReading(time, lv, exp), null);
            }
        }

        var full = await StatScanner.ScanAsync(shot, Fields, ExpTable.ToNext);
        if (full.Level is int level && full.Exp is long value)
        {
            _hudArea = full.HudBounds is { } b ? Around(b, shot.Size) : null;
            return new ReadOutcome(new ExpReading(time, level, value), null);
        }
        _hudArea = null;
        return new ReadOutcome(null, "找不到等級與經驗值");
    }

    /// <summary>狀態列範圍往外留一些空間（數字變長、畫面小幅移動），換成比例。</summary>
    private static RectangleF Around(RectangleF b, Size size)
    {
        float h = Math.Max(b.Height, 10);
        var r = RectangleF.FromLTRB(b.Left - h * 4, b.Top - h * 2, b.Right + h * 6, b.Bottom + h * 2);
        r.Intersect(new RectangleF(0, 0, size.Width, size.Height));
        return new RectangleF(r.X / size.Width, r.Y / size.Height, r.Width / size.Width, r.Height / size.Height);
    }
}
