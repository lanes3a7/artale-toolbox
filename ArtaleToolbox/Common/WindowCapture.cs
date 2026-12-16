using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace ArtaleToolbox.Common;

public sealed record WindowInfo(IntPtr Handle, string Title, string ProcessName)
{
    public override string ToString() => $"{Title}  ({ProcessName})";
}

/// <summary>
/// 擷取指定視窗的畫面。用 PrintWindow 向 Windows 要該視窗本身的內容，所以被其他視窗擋住也能擷取；
/// 只讀取畫面，不會對遊戲送出任何輸入。
/// </summary>
public static class WindowCapture
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private const uint PW_CLIENTONLY = 0x1, PW_RENDERFULLCONTENT = 0x2;
    private const int DWMWA_CLOAKED = 14;

    /// <summary>列出可擷取的頂層視窗（可見、有標題、非本程式）。</summary>
    public static List<WindowInfo> ListWindows()
    {
        var result = new List<WindowInfo>();
        int self = Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == self) return true;
            var sb = new StringBuilder(GetWindowTextLength(h) + 1);
            GetWindowText(h, sb, sb.Capacity);
            string process;
            try { process = Process.GetProcessById((int)pid).ProcessName; }
            catch (ArgumentException) { return true; }        // 行程剛結束
            catch (InvalidOperationException) { return true; }
            result.Add(new WindowInfo(h, sb.ToString(), process));
            return true;
        }, IntPtr.Zero);
        return result.OrderBy(w => w.Title, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>擷取視窗客戶區（不含標題列）。失敗時回傳 null 並說明原因。</summary>
    public static Bitmap? CaptureClient(IntPtr hwnd, out string? error)
    {
        error = null;
        if (!IsWindow(hwnd)) { error = "找不到遊戲視窗，可能已經關閉，請重新選擇。"; return null; }
        if (IsIconic(hwnd)) { error = "遊戲視窗已最小化，無法擷取。"; return null; }
        if (!GetClientRect(hwnd, out var rc) || rc.Right <= 0 || rc.Bottom <= 0) { error = "無法取得遊戲視窗大小。"; return null; }

        var bmp = new Bitmap(rc.Right, rc.Bottom, PixelFormat.Format32bppArgb);
        bool ok;
        using (var g = Graphics.FromImage(bmp))
        {
            IntPtr hdc = g.GetHdc();
            try { ok = PrintWindow(hwnd, hdc, PW_CLIENTONLY | PW_RENDERFULLCONTENT); }
            finally { g.ReleaseHdc(hdc); }
        }

        if (!ok || IsMostlyBlack(bmp))
        {
            // 備援：直接從螢幕截取（視窗需在最上層、未被遮住）
            var origin = Point.Empty;
            ClientToScreen(hwnd, ref origin);
            using (var g = Graphics.FromImage(bmp))
                g.CopyFromScreen(origin, Point.Empty, bmp.Size);
            if (IsMostlyBlack(bmp))
            {
                bmp.Dispose();
                error = "擷取到黑畫面。若遊戲以系統管理員身分執行，請也用系統管理員身分開啟本程式；並確認已關閉 HDR。";
                return null;
            }
        }
        return bmp;
    }

    private static bool IsMostlyBlack(Bitmap bmp)
    {
        int bright = 0, samples = 0;
        for (int y = bmp.Height / 20; y < bmp.Height; y += Math.Max(1, bmp.Height / 10))
        for (int x = bmp.Width / 20; x < bmp.Width; x += Math.Max(1, bmp.Width / 10))
        {
            var c = bmp.GetPixel(x, y);
            samples++;
            if (c.R + c.G + c.B > 30) bright++;
        }
        return bright * 10 < samples; // 九成以上的取樣點都是黑的
    }
}
