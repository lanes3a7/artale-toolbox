using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

/// <summary>一組有名稱的重生秒數（例如「魚屋」），可以存多組、隨時切換套用。</summary>
public sealed class RespawnPreset : IPreset<RespawnPreset>
{
    public string Name { get; set; } = "";
    public double FirstRespawnSeconds { get; set; } = 25;
    public double SecondRespawnSeconds { get; set; } = 63;
    public bool SecondEnabled { get; set; } = true;
    public double ThirdRespawnSeconds { get; set; } = 101;
    public bool ThirdEnabled { get; set; }
    public double WarnSeconds { get; set; } = 5;

    public static RespawnPreset From(string name, Settings s) => new()
    {
        Name = name,
        FirstRespawnSeconds = s.FirstRespawnSeconds,
        SecondRespawnSeconds = s.SecondRespawnSeconds,
        SecondEnabled = s.SecondEnabled,
        ThirdRespawnSeconds = s.ThirdRespawnSeconds,
        ThirdEnabled = s.ThirdEnabled,
        WarnSeconds = s.WarnSeconds,
    };

    public void ApplyTo(Settings s)
    {
        s.FirstRespawnSeconds = FirstRespawnSeconds;
        s.SecondRespawnSeconds = SecondRespawnSeconds;
        s.SecondEnabled = SecondEnabled;
        s.ThirdRespawnSeconds = ThirdRespawnSeconds;
        s.ThirdEnabled = ThirdEnabled;
        s.WarnSeconds = WarnSeconds;
    }

    public RespawnPreset Clone() => (RespawnPreset)MemberwiseClone();

    /// <summary>選單上顯示的摘要，例如「魚屋（25／63 秒）」。</summary>
    public string Summary
    {
        get
        {
            var times = new List<double> { FirstRespawnSeconds };
            if (SecondEnabled) times.Add(SecondRespawnSeconds);
            if (ThirdEnabled) times.Add(ThirdRespawnSeconds);
            return $"{Name}（{string.Join("／", times.Select(t => t.ToString("0")))} 秒）";
        }
    }

    public override string ToString() => Name;
}
