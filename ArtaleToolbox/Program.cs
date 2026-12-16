using ArtaleToolbox.Platform;

namespace ArtaleToolbox;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
#if SMOKE_TEST
        ApplicationConfiguration.Initialize();
        SmokeTest.Run(args[0], args.Length > 1 ? args[1] : null);
        return;
#endif
        using var mutex = new Mutex(true, "ArtaleToolbox_SingleInstance", out bool isNew);
        if (!isNew)
        {
            MessageBox.Show($"{AppShell.AppName}已經在執行中。", AppShell.AppName);
            return;
        }

        MigrateOldSettings();
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }

    /// <summary>v4.1 前叫 GameToolbox：把舊的設定資料夾 %AppData%\GameToolbox 搬到 %AppData%\ArtaleToolbox（只搬一次）。</summary>
    private static void MigrateOldSettings()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string oldDir = Path.Combine(appData, "GameToolbox"), newDir = Path.Combine(appData, "ArtaleToolbox");
        try
        {
            if (Directory.Exists(oldDir) && !Directory.Exists(newDir))
                Directory.Move(oldDir, newDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 搬不動（例如舊版還開著）就用預設值，不影響啟動
        }
    }
}
