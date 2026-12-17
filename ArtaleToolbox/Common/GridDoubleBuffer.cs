using System.Reflection;

namespace ArtaleToolbox.Common;

public static class GridDoubleBuffer
{
    /// <summary>
    /// 表格先在背景畫好再顯示（DoubleBuffered 是 protected，用反射打開）。重算時一次更新很多格不會逐格閃爍，
    /// 而且只影響表格本身，捲動不會像整塊 WS_EX_COMPOSITED 那樣變卡。
    /// </summary>
    public static void Enable(DataGridView grid) =>
        typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(grid, true);
}
