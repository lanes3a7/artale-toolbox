namespace ArtaleToolbox.Common.GameScan;

/// <summary>可以從遊戲畫面（角色資料視窗）辨識的數值。</summary>
public enum StatField { Level, Accuracy, Int, Luk, Exp }

public static class StatFields
{
    public static string Name(StatField f) => f switch
    {
        StatField.Level => "等級",
        StatField.Accuracy => "命中率",
        StatField.Int => "智力",
        StatField.Luk => "幸運",
        StatField.Exp => "經驗值",
        _ => f.ToString(),
    };
}
