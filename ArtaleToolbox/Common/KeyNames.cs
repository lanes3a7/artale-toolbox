namespace ArtaleToolbox.Common;

public static class KeyNames
{
    /// <summary>把含修飾鍵的 Keys 轉成「Ctrl+Shift+F1」這類好讀的文字。</summary>
    public static string Format(Keys key)
    {
        var parts = new List<string>();
        if (key.HasFlag(Keys.Control)) parts.Add("Ctrl");
        if (key.HasFlag(Keys.Shift)) parts.Add("Shift");
        if (key.HasFlag(Keys.Alt)) parts.Add("Alt");
        parts.Add((key & Keys.KeyCode) switch
        {
            >= Keys.D0 and <= Keys.D9 and var k => ((int)k - (int)Keys.D0).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 and var k => "Num" + ((int)k - (int)Keys.NumPad0),
            Keys.Oemtilde => "`",
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            Keys.OemOpenBrackets => "[",
            Keys.Oem6 => "]",
            Keys.Oem5 => "\\",
            Keys.Oem1 => ";",
            Keys.Oem7 => "'",
            Keys.Oemcomma => ",",
            Keys.OemPeriod => ".",
            Keys.OemQuestion => "/",
            Keys.Return => "Enter",
            Keys.Next => "PageDown",
            Keys.Prior => "PageUp",
            var k => k.ToString(),
        });
        return string.Join("+", parts);
    }

    public static bool IsModifier(Keys keyCode) => keyCode is
        Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
        Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
        Keys.Menu or Keys.LMenu or Keys.RMenu or
        Keys.LWin or Keys.RWin;
}
