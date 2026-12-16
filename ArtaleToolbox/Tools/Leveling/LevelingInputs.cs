using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.Leveling;

/// <summary>鍊等換怪計算機的輸入值，關閉時存到 %AppData%\ArtaleToolbox\leveling-calculator.json。</summary>
public sealed class LevelingInputs
{
    public int Main { get; set; } = 300;
    public int Secondary { get; set; } = 50;
    public int Attack { get; set; } = 60;
    public int Mastery { get; set; } = 60;
    public decimal WeaponCoef { get; set; } = 3.4m;
    public int CritRate { get; set; } = 55;
    public int CritDamage { get; set; } = 240;

    public SkillInput Skill1 { get; set; } = new() { Name = "二連箭", Percent = 65, Lines = 2, Targets = 1 };
    public SkillInput Skill2 { get; set; } = new() { Name = "疾風射擊", Percent = 160, Lines = 1, Targets = 4 };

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
    }

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "leveling-calculator.json");

    public static LevelingInputs Load() => JsonFile.Load<LevelingInputs>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
