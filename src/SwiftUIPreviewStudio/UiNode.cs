namespace SwiftUIPreviewStudio;

internal sealed class UiNode
{
    public string Type { get; init; } = "VStack";
    public string Text { get; set; } = string.Empty;
    public string IconName { get; set; } = string.Empty;
    public string TabTitle { get; set; } = string.Empty;
    public List<UiNode> Children { get; } = new();
    public bool IsTabView => Type == "TabView";
}