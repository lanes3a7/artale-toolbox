using GameToolbox.Tools.AccCalculator;
using GameToolbox.Tools.BossTimer;
using GameToolbox.Tools.ExpCalculator;
using GameToolbox.Tools.ExpTracker;
using GameToolbox.Tools.Leveling;
using GameToolbox.Tools.RespawnTimer;

namespace GameToolbox.Platform;

public static class ToolRegistry
{
    /// <summary>工具目錄顯示的工具，依序排列。</summary>
    public static readonly IReadOnlyList<ITool> All = new ITool[]
    {
        new RespawnTimerTool(),
        new ExpCalculatorTool(),
        new AccCalculatorTool(),
        new ExpTrackerTool(),
        new BossTimerTool(),
        new LevelingTool(),
    };
}
