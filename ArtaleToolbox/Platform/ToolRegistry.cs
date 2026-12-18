using ArtaleToolbox.Tools.AccCalculator;
using ArtaleToolbox.Tools.BossTimer;
using ArtaleToolbox.Tools.ExpCalculator;
using ArtaleToolbox.Tools.ExpTracker;
using ArtaleToolbox.Tools.Leveling;
using ArtaleToolbox.Tools.MageBomb;
using ArtaleToolbox.Tools.PartyExp;
using ArtaleToolbox.Tools.RespawnTimer;
using ArtaleToolbox.Tools.StatRatio;

namespace ArtaleToolbox.Platform;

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
        new StatRatioTool(),
        new MageBombTool(),
        new PartyExpTool(),
    };
}
