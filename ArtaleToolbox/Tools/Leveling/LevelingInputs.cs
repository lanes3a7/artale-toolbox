using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.Leveling;

/// <summary>有效輸出經驗比較的輸入值，關閉時存到 %AppData%\ArtaleToolbox\leveling-calculator.json。</summary>
public sealed class LevelingInputs
{
    /// <summary>能力值視窗上的表攻（最小、最大）。</summary>
    public int MinDamage { get; set; } = 360;
    public int MaxDamage { get; set; } = 642;

    /// <summary>算命中率用：角色等級與能力值視窗上的命中。</summary>
    public int CharLevel { get; set; } = 54;
    public int Accuracy { get; set; } = 120;
    public int CritRate { get; set; } = 55;
    public int CritDamage { get; set; } = 240;

    public SkillInput Skill1 { get; set; } = new() { Name = "技能1", Percent = 65, Lines = 2, Targets = 1 };
    public SkillInput Skill2 { get; set; } = new() { Name = "技能2", Percent = 160, Lines = 1, Targets = 4 };

    /// <summary>是否比較兩招技能；預設只算技能 1，按「新增技能比較」才出現技能 2。</summary>
    public bool CompareSkills { get; set; }

    public bool DefenseBreak { get; set; }

    public List<MonsterInput> Monsters { get; set; } = new()
    {
        new() { Name = "沙漠毒蠍", Hp = 780, Exp = 58, PhysDef = 40 },
        new() { Name = "洛伊德", Hp = 4400, Exp = 168, PhysDef = 180 },
        new() { Name = "刺棘魚", Hp = 17000, Exp = 1400, PhysDef = 645 },
    };

    public sealed class SkillInput
    {
        public string Name { get; set; } = "";
        public decimal Percent { get; set; } = 100;
        public int Lines { get; set; } = 1;
        public decimal Targets { get; set; } = 1;
    }

    public sealed class MonsterInput
    {
        public string Name { get; set; } = "";
        public long Hp { get; set; }
        public long Exp { get; set; }
        public int PhysDef { get; set; }
        public int Level { get; set; }
        public int Avoid { get; set; }
    }

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "leveling-calculator.json");

    public static LevelingInputs Load() => JsonFile.Load<LevelingInputs>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
