using System.Text.Json;

namespace ArtaleToolbox.Tools.ExpCalculator;

/// <summary>計算機的輸入值，關閉時存到 %AppData%\ArtaleToolbox\exp-calculator.json，下次開啟沿用。</summary>
public sealed class ExpInputs
{
    public int CurrentLevel { get; set; } = 1;
    public long CurrentExp { get; set; }
    public int TargetLevel { get; set; } = 10;
    public int IntervalMinutes { get; set; } = 10;
    public long ExpPerInterval { get; set; } = 1000;

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArtaleToolbox", "exp-calculator.json");

    public static ExpInputs Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<ExpInputs>(File.ReadAllText(FilePath)) ?? new ExpInputs();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 讀不到上次的輸入不影響使用，直接用預設值
        }
        return new ExpInputs();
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
