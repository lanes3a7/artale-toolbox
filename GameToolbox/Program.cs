using GameToolbox.Platform;

namespace GameToolbox;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, "GameToolbox_SingleInstance", out bool isNew);
        if (!isNew)
        {
            MessageBox.Show($"{AppShell.AppName}已經在執行中。", AppShell.AppName);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }
}
