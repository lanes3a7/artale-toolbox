namespace ArtaleToolbox.Platform;

public static class AppShell
{
    public const string AppName = "Artale 小工具箱";

    /// <summary>顯示用的版本號，例如「v1.0」（取自專案檔的 Version）。</summary>
    public static string VersionText { get; } = FormatVersion(typeof(AppShell).Assembly.GetName().Version);

    private static string FormatVersion(Version? v) => v is null ? "" : $"v{v.Major}.{v.Minor}";

    private static Icon? _icon;

    /// <summary>程式圖示（exe 與所有視窗共用）。</summary>
    public static Icon AppIcon => _icon ??= LoadIcon();

    private static Icon LoadIcon()
    {
        using var stream = typeof(AppShell).Assembly.GetManifestResourceStream("ArtaleToolbox.App.ico");
        return stream is null ? SystemIcons.Application : new Icon(stream);
    }

    /// <summary>正在結束整個程式（此時關閉工具視窗不應再跳回目錄）。</summary>
    public static bool IsExiting { get; private set; }

    public static void Exit()
    {
        IsExiting = true;
        Application.Exit();
    }
}
