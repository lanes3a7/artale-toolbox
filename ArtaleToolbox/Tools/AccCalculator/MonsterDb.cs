using System.Text.Json;

namespace ArtaleToolbox.Tools.AccCalculator;

public sealed record Monster(
    string Name, int Level, int Avoid, long Hp, long Exp, bool[] Weak, bool[] Strong, bool[] Immune,
    int? Mp = null, int? PhysDef = null, int? MagicDef = null,
    string[]? Drops = null, string[]? UnverifiedDrops = null, string[]? Maps = null, string? Img = null)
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
/// 內建怪物資料（670 筆，依等級排序），以 boa19950303-artale 命中率表（Artale）為準：
/// 該表有的怪物，等級、閃避、HP、經驗值都用它的數值（新加坡、新葉城等地圖 Artale 有調過等級）；
/// 該表沒填閃避的，以同等級命中需求反推（需求 = 55 × 閃避 ÷ 15）。
/// MP、物防、魔防、掉落物、出沒地圖取自 a2983456456/artale-drop（玩家整理，UnverifiedDrops 是尚未驗證的掉落）。
/// 介面目前只用到等級、閃避、HP、經驗值、屬性與圖片；MP、防禦、掉落、地圖先存著備用。
/// 圖片（Data/img，縮到 128 像素內）取自 boa19950303-artale 的 monster-img，沒有的用 Maple-ACC-calculator 的 images。
/// 困拉黑球、魔精靈只有「Artale 大法 1 刀魔攻需求表」的 HP、魔防、屬性，等級暫定 120，閃避、經驗值還不知道（填 0）；
/// 原本 35 級、HP 14800 的「魔精靈」沒有地圖、對不上 Artale，已刪除。
/// 屬性有幾隻照該表改過（Artale 改過的克制，見 TODO.md）。
/// 其餘怪物與屬性資料取自 a2983456456/Maple-ACC-calculator（MapleLegends 數值，與 Artale 可能有出入）。
/// </summary>
public static class MonsterDb
{
    private static readonly Lazy<IReadOnlyList<Monster>> Data = new(Load);

    public static IReadOnlyList<Monster> All => Data.Value;

    private static readonly Dictionary<string, Image?> Images = new();

    /// <summary>怪物圖片（內嵌資源，第一次用到才讀入並快取）；沒有圖片時回傳 null。</summary>
    public static Image? ImageOf(Monster m)
    {
        if (m.Img is not { } key)
            return null;
        if (!Images.TryGetValue(key, out var image))
        {
            using var stream = typeof(MonsterDb).Assembly.GetManifestResourceStream("ArtaleToolbox.MonsterImg." + key);
            // Image.FromStream 需要串流在圖片使用期間保持開啟，先複製成獨立的 Bitmap
            if (stream is not null)
            {
                using var loaded = Image.FromStream(stream);
                image = new Bitmap(loaded);
            }
            Images[key] = image;
        }
        return image;
    }

    private static IReadOnlyList<Monster> Load()
    {
        using var stream = typeof(MonsterDb).Assembly.GetManifestResourceStream("ArtaleToolbox.Monsters.json")
            ?? throw new InvalidOperationException("找不到內建怪物資料 ArtaleToolbox.Monsters.json");
        var list = JsonSerializer.Deserialize<List<Monster>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("內建怪物資料格式錯誤");
        return list;
    }
}
