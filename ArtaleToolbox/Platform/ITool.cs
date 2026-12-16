namespace ArtaleToolbox.Platform;

/// <summary>工具目錄裡的一個工具。新增工具時實作這個介面，並登記到 ToolRegistry。</summary>
public interface ITool
{
    string Name { get; }
    string Description { get; }

    /// <summary>在圓形徽章內畫出白色圖示（座標為邏輯像素）。</summary>
    void DrawIcon(Graphics g, RectangleF bounds);

    /// <summary>建立工具視窗。關閉視窗即回到工具目錄。</summary>
    Form CreateWindow();
}
