using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.PartyExp;

/// <summary>吸趴經驗分配的輸入值，關閉時存到 %AppData%\ArtaleToolbox\party-exp.json。</summary>
public sealed class PartyExpInputs
{
    public string MonsterName { get; set; } = "";
    public long MonsterExp { get; set; } = 4000;
    public int MonsterLevel { get; set; }

    /// <summary>第一個是帶練者；預設帶練者加一個隊員。</summary>
    public List<Member> Members { get; set; } = new()
    {
        new Member { Name = "帶練者", Level = 173, Prayer = 50 },
        new Member { Name = "隊員1", Level = 108, Event = 150, HotTime = true, Prayer = 50 },
    };

    public sealed class Member
    {
        public string Name { get; set; } = "";
        public int Level { get; set; }

        /// <summary>活動經驗加倍 %（每次活動的等級區間和倍率都不同，自己填）。</summary>
        public int Event { get; set; }

        /// <summary>經驗加倍卷（藍卷 +100%）、hot time（+200%）。</summary>
        public bool Scroll { get; set; }
        public bool HotTime { get; set; }

        /// <summary>祈禱 %：0、25（死 7）、50（活 7）。</summary>
        public int Prayer { get; set; }
    }

    private static readonly string FilePath = JsonFile.AppDataPath("ArtaleToolbox", "party-exp.json");

    public static PartyExpInputs Load() => JsonFile.Load<PartyExpInputs>(FilePath);

    public void Save() => JsonFile.Save(FilePath, this);
}
