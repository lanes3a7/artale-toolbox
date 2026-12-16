namespace ArtaleToolbox.Platform;

/// <summary>發現新版時的詢問視窗：立即升級（下載並自動換檔重開）、稍後再說、略過這個版本。</summary>
public sealed class UpdateForm : Form
{
    private readonly UpdateInfo _info;
    private readonly Button _upgrade, _later, _skip;
    private readonly ProgressBar _bar;
    private readonly Label _status;
    private CancellationTokenSource? _download;

    public UpdateForm(UpdateInfo info)
    {
        _info = info;
        Icon = AppShell.AppIcon;
        Text = $"{AppShell.AppName}：有新版本";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Microsoft JhengHei UI", 10);
        BackColor = Color.FromArgb(250, 238, 210);
        ClientSize = new Size(480, 360);
        Padding = new Padding(16);

        var title = new Label
        {
            Text = $"新版本 v{info.Version.Major}.{info.Version.Minor} 已推出（目前是 {AppShell.VersionText}）",
            Font = new Font("Microsoft JhengHei UI", 12, FontStyle.Bold),
            ForeColor = Color.FromArgb(110, 60, 20),
            Dock = DockStyle.Top,
            Height = 32,
        };
        var notesTitle = new Label { Text = "更新內容：", Dock = DockStyle.Top, Height = 24 };
        var notes = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(info.Notes) ? "（沒有說明）" : info.Notes.ReplaceLineEndings("\r\n"),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(255, 250, 238),
            Dock = DockStyle.Fill,
            TabStop = false,
        };
        _status = new Label { Text = "要現在升級嗎？升級時會自動下載、關閉並重新開啟工具箱。", Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 8, 0, 0) };
        _bar = new ProgressBar { Dock = DockStyle.Bottom, Height = 18, Visible = false, Maximum = 1000 };

        _upgrade = new Button { Text = "立即升級", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
        _later = new Button { Text = "稍後再說", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
        _skip = new Button { Text = "略過這個版本", AutoSize = true };
        _upgrade.Click += async (_, _) => await UpgradeAsync();
        _later.Click += (_, _) => Close();
        _skip.Click += (_, _) => { Updater.Skip(_info); Close(); };
        AcceptButton = _upgrade;
        CancelButton = _later;

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 8, 0, 0), WrapContents = false };
        buttons.Controls.AddRange(new Control[] { _upgrade, _later, _skip });

        Controls.Add(notes);
        Controls.Add(notesTitle);
        Controls.Add(title);
        Controls.Add(_bar);
        Controls.Add(_status);
        Controls.Add(buttons);
        ActiveControl = _upgrade; // 不要讓更新內容一打開就被全選
    }

    private async Task UpgradeAsync()
    {
        if (!Updater.CanReplaceSelf())
        {
            MessageBox.Show(this, "工具箱所在的資料夾無法寫入（例如放在 Program Files），沒辦法自動換檔。\n將開啟下載頁，請手動下載新的 ArtaleToolbox.exe 取代舊檔。",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Updater.OpenPage(_info);
            Close();
            return;
        }

        _upgrade.Enabled = _skip.Enabled = false;
        _later.Text = "取消";
        _bar.Visible = true;
        _status.Text = $"下載中…（{_info.Size / 1048576.0:0.0} MB）";
        _download = new CancellationTokenSource();
        try
        {
            await Updater.DownloadAsync(_info, new Progress<double>(p => _bar.Value = (int)(p * 1000)), _download.Token);
            _status.Text = "下載完成，正在重新開啟工具箱…";
            Updater.ApplyAndRestart();
        }
        catch (OperationCanceledException)
        {
            Close();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (IsDisposed)
                return;
            _bar.Visible = false;
            _upgrade.Enabled = _skip.Enabled = true;
            _later.Text = "稍後再說";
            _status.Text = "升級失敗：" + ex.Message;
            if (MessageBox.Show(this, $"升級失敗：{ex.Message}\n\n要開啟下載頁手動下載嗎？", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                Updater.OpenPage(_info);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _download?.Cancel();
        base.OnFormClosing(e);
    }
}
