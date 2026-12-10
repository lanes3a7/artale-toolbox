namespace GameToolbox.Platform;

public static class AppShell
{
    public const string AppName = "遊戲小工具箱";

    /// <summary>顯示用的版本號，例如「v1.0」（取自專案檔的 Version）。</summary>
    public static string VersionText { get; } = FormatVersion(typeof(AppShell).Assembly.GetName().Version);

    private static string FormatVersion(Version? v) => v is null ? "" : $"v{v.Major}.{v.Minor}";

    /// <summary>正在結束整個程式（此時關閉工具視窗不應再跳回目錄）。</summary>
    public static bool IsExiting { get; private set; }

    public static void Exit()
    {
        IsExiting = true;
        Application.Exit();
    }
}
