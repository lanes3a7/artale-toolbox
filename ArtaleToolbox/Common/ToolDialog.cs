namespace ArtaleToolbox.Common;

/// <summary>
/// 設定類對話框的共用外框：固定大小、置頂、依內容自動撐開、統一字型，底部「確定／取消」。
/// 子類別用 <see cref="SetContent"/> 放入內容列，並覆寫 <see cref="TryCommit"/>：檢查通過並寫回設定時回傳 true。
/// </summary>
public abstract class ToolDialog : Form
{
    protected ToolDialog(string title)
    {
        Icon = ArtaleToolbox.Platform.AppShell.AppIcon;
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Microsoft JhengHei UI", 10);
        Padding = new Padding(12);
    }

    /// <summary>由上而下排好內容，最後加上「確定／取消」。</summary>
    protected void SetContent(params Control[] rows)
    {
        var ok = new Button { Text = "確定", AutoSize = true };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            if (!TryCommit())
                return;
            DialogResult = DialogResult.OK;
            Close();
        };
        AcceptButton = ok;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right,
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);

        // 外層自動大小版面，讓視窗依內容撐開（子控制項不可用 Dock，否則會反過來被視窗寬度限制）
        var root = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1 };
        foreach (var row in rows)
            root.Controls.Add(row);
        root.Controls.Add(buttons);
        Controls.Add(root);
    }

    /// <summary>按「確定」時呼叫；回傳 false 時對話框保持開著。</summary>
    protected abstract bool TryCommit();

    /// <summary>顯示警告並回傳 false，方便 <c>return Warn("…")</c>。</summary>
    protected bool Warn(string message)
    {
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    // ───────────── 常用小元件 ─────────────

    public static Label FieldLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 8, 3) };

    public static Label HintLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.DimGray,
        Margin = new Padding(3, 8, 3, 8),
    };

    public static Label SectionTitle(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Microsoft JhengHei UI", 10, FontStyle.Bold),
        Margin = new Padding(3, 8, 3, 2),
    };

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }
}
