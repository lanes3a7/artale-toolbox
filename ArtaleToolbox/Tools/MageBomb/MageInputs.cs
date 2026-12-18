using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.MageBomb;

/// <summary>大法炸怪魔攻需求的輸入值，關閉時存到 %AppData%\ArtaleToolbox\mage-bomb.json。</summary>
public sealed class MageInputs
{
    /// <summary>職業（冰雷、火毒、烈焰巫師、主教）；Skill 是它的大招，舊設定只有 Skill。</summary>
    public string Job { get; set; } = "冰雷";
    public MageSkill Skill { get; set; } = MageSkill.Blizzard;
    public int SkillLevel { get; set; } = 30;

    /// <summary>能力值視窗上的魔攻與智力（總值）。</summary>
    public int Matk { get; set; } = 1279;
    public int Int { get; set; } = 1149;
    public int CharLevel { get; set; } = 120;
    public int Mastery { get; set; } = 80;

    /// <summary>魔防消除、魔力激發的傷害倍率（%）。</summary>
    public int Crash { get; set; } = 110;
    public int Amplify { get; set; } = 150;

    /// <summary>幾下打死。</summary>
    public int Hits { get; set; } = 1;

    public List<MonsterInput> Monsters { get; set; } = new();

    public sealed class MonsterInput
    {
        public string Name { get; set; } = "";
        public int Level { get; set; }
        public long Hp { get; set; }
        public int MagicDef { get; set; }

        /// <summary>自己改過的屬性倍率；null 表示依怪物資料自動判斷。</summary>
        public double? Element { get; set; }

        /// <summary>原表的屬性標記（「帶入」的怪）；null 表示依內建怪物資料判斷屬性。</summary>
        public string? Tag { get; set; }
    }

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "mage-bomb.json");

    public static MageInputs Load() => JsonFile.Load<MageInputs>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
