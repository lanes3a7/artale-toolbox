using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.RespawnTimer;

public enum ThemeStyle
{
    /// <summary>原本的白底黑字版本。</summary>
    Minimal,
    /// <summary>暖色木框、描邊大數字、血條式進度條的奇幻冒險風格。</summary>
    Adventure,
}

/// <summary>計時視窗的外觀。Size 為 100% 縮放下的視窗大小，實際會依螢幕 DPI 放大。</summary>
public sealed record Theme(string Id, string Name, ThemeStyle Style, Size Size, Color Background, bool RoundedCorners)
{
    public static readonly Theme Normal = new("normal", "一般", ThemeStyle.Adventure, new Size(190, 150),
        Color.FromArgb(92, 58, 30), RoundedCorners: true);

    public static readonly Theme Minimal = new("minimal", "極簡", ThemeStyle.Minimal, new Size(180, 110),
        Color.White, RoundedCorners: false);

    public static readonly IReadOnlyList<Theme> All = new[] { Normal, Minimal };

    public static Theme FromId(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Normal;
}
