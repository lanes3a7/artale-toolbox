using System.Diagnostics;

using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>
/// 生怪倒數的狀態與按鍵判斷：按一下重置、連按 N 下重置、停止。
/// 獨立的生怪倒數浮窗和經驗效率浮窗（合併顯示）共用，設定也共用同一份 <see cref="Settings"/>。
/// </summary>
public sealed class RespawnCounter
{
    private readonly Stopwatch _stopwatch = new();
    private int _presses; // 「連按重置」鍵目前累積的次數，任何重置都會歸零

    public RespawnCounter(Settings settings) => Settings = settings;

    public Settings Settings { get; }

    public RespawnState State => RespawnClock.Compute(_stopwatch.IsRunning ? _stopwatch.Elapsed.TotalSeconds : null, Settings);

    /// <summary>處理全域按鍵；觸發重置時回傳 true。</summary>
    public bool HandleKey(Keys key)
    {
        if (Settings.SingleResetEnabled && key == Settings.ResetKey)
        {
            Reset();
            return true;
        }
        if (Settings.DoubleResetEnabled && key == Settings.DoubleResetKey && ++_presses >= Settings.PressCount)
        {
            Reset();
            return true;
        }
        return false;
    }

    /// <summary>這個鍵是否被生怪倒數使用（用來檢查和其他熱鍵衝突）。</summary>
    public bool Uses(Keys key) =>
        (Settings.SingleResetEnabled && key == Settings.ResetKey) || (Settings.DoubleResetEnabled && key == Settings.DoubleResetKey);

    public void Reset()
    {
        _presses = 0;
        _stopwatch.Restart();
    }

    public void Stop()
    {
        _presses = 0;
        _stopwatch.Reset();
    }

    /// <summary>連按計數歸零（例如開過設定視窗後）。</summary>
    public void ClearPresses() => _presses = 0;

    /// <summary>倒數的數字與說明，例如（"18", "第一次重生（25 秒）"）。</summary>
    public (string Digits, string Caption) Describe()
    {
        var state = State;
        return state.Phase switch
        {
            RespawnPhase.Idle => ("--", IdleHint()),
            RespawnPhase.Counting => (Math.Ceiling(state.Remaining).ToString("0"), $"第{StageName(state.Stage)}次重生（{state.Target:0} 秒）"),
            _ => ("0", "已重生，請按重置"),
        };
    }

    public string IdleHint()
    {
        var ways = new List<string>();
        if (Settings.SingleResetEnabled) ways.Add($"按 {KeyNames.Format(Settings.ResetKey)}");
        if (Settings.DoubleResetEnabled) ways.Add($"按 {Settings.PressCount} 下 {KeyNames.Format(Settings.DoubleResetKey)}");
        return ways.Count == 0 ? "右鍵選單 → 立即重置" : string.Join(" 或 ", ways) + " 開始";
    }

    private static string StageName(int stage) => stage switch { 1 => "一", 2 => "二", 3 => "三", _ => stage.ToString() };
}
