using GameToolbox.Platform;

namespace GameToolbox;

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
