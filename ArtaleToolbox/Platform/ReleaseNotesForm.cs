using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ArtaleToolbox.Platform;

/// <summary>
/// 版本資訊：列出每一版更新了什麼。內容來自內嵌的 CHANGELOG.md（只取「## vX.Y」開始的各版段落），
/// 以簡單的格式顯示：版本標題放大加粗、**粗體** 保留、`程式碼` 去掉反引號。
/// </summary>
public sealed partial class ReleaseNotesForm : Form
{
    public const string ReleasesUrl = "https://github.com/lanes3a7/artale-toolbox/releases";

    private static readonly Color Ink = Color.FromArgb(74, 42, 16);
    private static readonly Color Accent = Color.FromArgb(200, 90, 20);

    private readonly Font _heading = new("Microsoft JhengHei UI", 13, FontStyle.Bold);
    private readonly Font _bold = new("Microsoft JhengHei UI", 10, FontStyle.Bold);

    private readonly RichTextBox _box;

    public ReleaseNotesForm()
    {
        Icon = AppShell.AppIcon;
        Text = $"{AppShell.AppName}：版本資訊";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Microsoft JhengHei UI", 10);
        BackColor = Color.FromArgb(250, 238, 210);
        ClientSize = new Size(600, 560);
        MinimumSize = new Size(420, 320);
        Padding = new Padding(12);

        var box = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(255, 250, 238),
            DetectUrls = false,
            TabStop = false,
        };
        _box = box;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 10, 0, 0), WrapContents = false };
        var close = new Button { Text = "關閉", AutoSize = true, DialogResult = DialogResult.Cancel };
        var link = new LinkLabel { Text = "在 GitHub 查看所有版本", AutoSize = true, Margin = new Padding(3, 8, 16, 3) };
        link.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(ReleasesUrl) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        };
        bottom.Controls.Add(close);
        bottom.Controls.Add(link);
        CancelButton = close;

        // RichTextBox 外面包一層留白
        var frame = new Panel { Dock = DockStyle.Fill, BackColor = box.BackColor, Padding = new Padding(12, 8, 4, 8) };
        frame.Controls.Add(box);
        Controls.Add(frame);
        Controls.Add(bottom);
        ActiveControl = close;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // 要在 RichTextBox 建立好之後才寫入，否則字型與顏色在建立時會被清掉
        Render(_box, LoadChangelog());
        _box.Select(0, 0);
    }

    internal static string LoadChangelog()
    {
        using var stream = typeof(ReleaseNotesForm).Assembly.GetManifestResourceStream("ArtaleToolbox.Changelog.md");
        if (stream is null)
            return "";
        using var reader = new StreamReader(stream);
        string text = reader.ReadToEnd().ReplaceLineEndings("\n");
        int first = text.IndexOf("\n## v", StringComparison.Ordinal); // 「## 未發布」還沒發版，不顯示
        return first < 0 ? text : text[(first + 1)..];
    }

    private void Render(RichTextBox box, string markdown)
    {
        var heading = _heading;
        var bold = _bold;
        bool firstHeading = true;

        void Append(string text, Font font, Color color)
        {
            int start = box.TextLength;
            box.AppendText(text);
            box.Select(start, box.TextLength - start); // 先加字再設格式，否則 AppendText 會沿用前面的格式
            box.SelectionFont = font;
            box.SelectionColor = color;
        }

        foreach (var raw in markdown.Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (!firstHeading)
                    Append("\n", Font, Ink);
                string title = line[3..];
                if (title.StartsWith(AppShell.VersionText + "（", StringComparison.Ordinal) || title == AppShell.VersionText)
                    title += "　← 目前版本";
                Append(title + "\n", heading, firstHeading ? Accent : Ink);
                firstHeading = false;
                continue;
            }
            if (line.Length == 0)
                continue;

            // 清單項目用「•」，縮排的子項目用「◦」
            int indent = line.Length - line.TrimStart().Length;
            string body = line.TrimStart();
            string prefix = "";
            if (body.StartsWith("- ", StringComparison.Ordinal))
            {
                prefix = indent >= 2 ? "　　◦ " : "　• ";
                body = body[2..];
            }
            Append(prefix, Font, Ink);
            var parts = BoldPattern().Split(body.Replace("`", ""));
            for (int i = 0; i < parts.Length; i++)
                Append(parts[i], i % 2 == 1 ? bold : Font, Ink);
            Append("\n", Font, Ink);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _heading.Dispose();
            _bold.Dispose();
        }
        base.Dispose(disposing);
    }

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldPattern();
}
