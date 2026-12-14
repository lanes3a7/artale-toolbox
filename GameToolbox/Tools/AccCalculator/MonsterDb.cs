using System.Text.Json;

namespace GameToolbox.Tools.AccCalculator;

public sealed record Monster(
    string Name, int Level, int Avoid, long Hp, long Exp, bool[] Weak, bool[] Strong, bool[] Immune,
    int? Mp = null, int? PhysDef = null, int? MagicDef = null,
    string[]? Drops = null, string[]? UnverifiedDrops = null, string[]? Maps = null)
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
/// 內建怪物資料（669 筆，依等級排序），以 boa19950303-artale 命中率表（Artale）為準：
/// 該表有的怪物，等級、閃避、HP、經驗值都用它的數值（新加坡、新葉城等地圖 Artale 有調過等級）；
/// 該表沒填閃避的，以同等級命中需求反推（需求 = 55 × 閃避 ÷ 15）。
/// MP、物防、魔防、掉落物、出沒地圖取自 a2983456456/artale-drop（玩家整理，UnverifiedDrops 是尚未驗證的掉落）。
/// 其餘怪物與屬性資料取自 a2983456456/Maple-ACC-calculator（MapleLegends 數值，與 Artale 可能有出入）。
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
