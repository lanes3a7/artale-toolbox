namespace ArtaleToolbox.Common;

/// <summary>
/// 清空時當成 0（或最小值）的數字欄位。WinForms 原本的 NumericUpDown 清空後離開欄位，會恢復成原本的值。
/// </summary>
public class BlankAsZeroNumber : NumericUpDown
{
    protected override void ValidateEditText()
    {
        if (string.IsNullOrWhiteSpace(Text))
            Value = Math.Clamp(0, Minimum, Maximum); // 也會把欄位文字更新成 0
        else
            base.ValidateEditText();
    }
}
