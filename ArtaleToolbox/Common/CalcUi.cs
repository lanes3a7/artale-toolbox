namespace ArtaleToolbox.Common;

/// <summary>
/// 計算機型工具（命中、經驗、練等、屬性比例、大法炸怪、吸趴）共用的配色與版面元件。
/// 表單用 <c>using static ArtaleToolbox.Common.CalcUi;</c> 直接叫 NewTitle、NewLabel 等。
/// </summary>
public static class CalcUi
{
    public static readonly Color PageBack = Color.FromArgb(250, 238, 210);
    public static readonly Color Muted = Color.FromArgb(150, 115, 80);
    public static readonly Color Accent = Color.FromArgb(200, 85, 15);
    public static readonly Color Bad = Color.FromArgb(180, 40, 30);

    public static Label NewTitle(string text, int top = 0) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Brown,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", 11, FontStyle.Bold),
        Margin = new Padding(2, top, 2, 6),
    };

    /// <summary>輸入欄位左邊的標籤；<paramref name="right"/> 是和欄位之間的距離。</summary>
    public static Label NewLabel(string text, int right = 6) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Gfx.Ink,
        BackColor = Color.Transparent,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 5, right, 5),
    };

    /// <summary>小字說明，超過 <paramref name="maxWidth"/> 自動換行。</summary>
    public static Label NewHint(string text, int maxWidth, float size = 8.5f) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(maxWidth, 0),
        ForeColor = Muted,
        BackColor = Color.Transparent,
        Font = new Font("Microsoft JhengHei UI", size),
        Margin = new Padding(3, 2, 3, 4),
    };

    /// <summary>填滿欄位寬度的數字輸入；<paramref name="blankAsZero"/> 時清空視為 0。</summary>
    public static NumericUpDown NewNumber(decimal min, decimal max, int decimals = 0, decimal step = 1,
                                          bool thousands = false, bool blankAsZero = false)
    {
        var n = blankAsZero ? new BlankAsZeroNumber() : new NumericUpDown();
        n.Minimum = min;
        n.Maximum = max;
        n.DecimalPlaces = decimals;
        n.Increment = step;
        n.ThousandsSeparator = thousands;
        n.TextAlign = HorizontalAlignment.Right;
        n.Dock = DockStyle.Fill;
        n.Margin = new Padding(3, 3, 8, 3);
        return n;
    }

    /// <summary>可編輯的怪物／隊員表格的共同外觀：奶油底、淺棕標題列、欄寬依比例填滿。</summary>
    public static void StyleEditableGrid(DataGridView grid, bool userAddsRows)
    {
        GridDoubleBuffer.Enable(grid);
        grid.Dock = DockStyle.Fill;
        grid.Margin = new Padding(3, 6, 3, 0);
        grid.BackgroundColor = Color.FromArgb(255, 250, 238);
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; // 不用左右捲動
        grid.AllowUserToResizeRows = false;
        grid.AllowUserToAddRows = userAddsRows;
        grid.AllowUserToDeleteRows = userAddsRows;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Gfx.CreamBottom;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Gfx.Ink;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Microsoft JhengHei UI", 9, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(253, 222, 190);
        grid.DefaultCellStyle.SelectionForeColor = Gfx.Ink;
        grid.DefaultCellStyle.ForeColor = Gfx.Ink;
        grid.GridColor = Color.FromArgb(232, 214, 180);
    }
}
