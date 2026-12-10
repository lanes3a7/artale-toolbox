using System.Text.Json;

namespace GameToolbox.Tools.AccCalculator;

public sealed record Monster(string Name, int Level, int Avoid, long Hp, long Exp, bool[] Weak, bool[] Strong, bool[] Immune)
{
    private static readonly string[] ElementNames = { "冰", "雷", "火", "毒", "聖" };

    public static string Elements(bool[] flags)
    {
        var names = ElementNames.Where((_, i) => i < flags.Length && flags[i]).ToArray();
        return names.Length == 0 ? "—" : string.Join("、", names);
    }

    public override string ToString() => $"Lv.{Level,-3}  {Name}";
}

/// <summary>
/// 內建怪物資料（644 筆，依等級排序），取自 a2983456456/Maple-ACC-calculator 的 Monsters 資料，
/// 原為 MapleLegends 的數值，其他伺服器可能不同。
/// </summary>
public static class MonsterDb
{
    private static readonly Lazy<IReadOnlyList<Monster>> Data = new(Load);

    public static IReadOnlyList<Monster> All => Data.Value;

    private static IReadOnlyList<Monster> Load()
    {
        using var stream = typeof(MonsterDb).Assembly.GetManifestResourceStream("GameToolbox.Monsters.json")
            ?? throw new InvalidOperationException("找不到內建怪物資料 GameToolbox.Monsters.json");
        var list = JsonSerializer.Deserialize<List<Monster>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("內建怪物資料格式錯誤");
        return list;
    }
}
