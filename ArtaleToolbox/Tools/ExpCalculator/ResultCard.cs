using ArtaleToolbox.Common;

namespace ArtaleToolbox.Tools.ExpCalculator;

/// <summary>結果卡片：小標題、大數值、註記。</summary>
public sealed class ResultCard : CreamPanel
{
    private readonly Label _title = new() { AutoSize = false, Dock = DockStyle.Top, Height = 20, ForeColor = Gfx.Brown };
    private readonly Label _value = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Gfx.Ink, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _note = new() { AutoSize = false, Dock = DockStyle.Bottom, Height = 18, ForeColor = Color.FromArgb(150, 115, 80) };

    public ResultCard(string title, bool highlight = false)
    {
        Highlight = highlight;
        Padding = new Padding(14, 10, 10, 8);
        _title.Text = title;
        _title.Font = new Font("Microsoft JhengHei UI", 9);
        _value.Font = new Font("Microsoft JhengHei UI", 15, FontStyle.Bold);
        _note.Font = new Font("Microsoft JhengHei UI", 8.5f);
        foreach (var l in new[] { _title, _value, _note })
            l.BackColor = Color.Transparent;
        Controls.Add(_value);
        Controls.Add(_note);
        Controls.Add(_title);
    }

    public string Value { get => _value.Text; set => _value.Text = value; }
    public string Note { get => _note.Text; set => _note.Text = value; }
}
