using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ArtaleToolbox.Common;

/// <summary>
/// 全域低階鍵盤掛鉤。只「觀察」按鍵、不攔截，遊戲仍會收到同一個按鍵。
/// 必須在有訊息迴圈的 UI 執行緒建立。
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode, scanCode, flags, time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(Keys vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private readonly HookProc _proc; // 保留參考，避免被 GC 回收
    private readonly HashSet<Keys> _held = new();
    private IntPtr _hook;

    /// <summary>按下一個非修飾鍵時觸發（按住不放的自動重複不會重複觸發）。參數含修飾鍵。</summary>
    public event Action<Keys>? KeyPressed;

    public KeyboardHook()
    {
        _proc = HookCallback;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "無法安裝鍵盤掛鉤");
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var key = (Keys)info.vkCode;
            int msg = wParam.ToInt32();

            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                if (_held.Add(key) && !KeyNames.IsModifier(key))
                    KeyPressed?.Invoke(key | CurrentModifiers());
            }
            else if (msg is WM_KEYUP or WM_SYSKEYUP)
            {
                _held.Remove(key);
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static Keys CurrentModifiers()
    {
        Keys mods = Keys.None;
        if (GetAsyncKeyState(Keys.ControlKey) < 0) mods |= Keys.Control;
        if (GetAsyncKeyState(Keys.ShiftKey) < 0) mods |= Keys.Shift;
        if (GetAsyncKeyState(Keys.Menu) < 0) mods |= Keys.Alt;
        return mods;
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
