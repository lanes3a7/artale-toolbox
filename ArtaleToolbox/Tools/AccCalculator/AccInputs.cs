using System.Text.Json;

namespace ArtaleToolbox.Tools.AccCalculator;

/// <summary>命中率計算機的輸入值，關閉時存到 %AppData%\ArtaleToolbox\acc-calculator.json。</summary>
public sealed class AccInputs
{
    public int CharLevel { get; set; } = 1;
    public AttackType Type { get; set; } = AttackType.Physical;
    public int MainStat { get; set; } = 4;
    public int Luk { get; set; } = 4;
    public string? MonsterName { get; set; }
    public int MonLevel { get; set; } = 1;
    public int MonAvoid { get; set; }


    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArtaleToolbox", "acc-calculator.json");

    public static AccInputs Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AccInputs>(File.ReadAllText(FilePath)) ?? new AccInputs();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 讀不到上次輸入就用預設值
        }
        return new AccInputs();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 記不住上次輸入不影響使用
        }
    }
}
