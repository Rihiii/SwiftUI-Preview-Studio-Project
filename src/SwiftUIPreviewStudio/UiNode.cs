namespace SwiftUIPreviewStudio;

internal sealed class UiNode
{
    public string Type { get; init; } = "VStack";
    public string Text { get; set; } = string.Empty;
    public string IconName { get; set; } = string.Empty;
    public string SystemImage { get; set; } = string.Empty;
    public string TabTitle { get; set; } = string.Empty;
    public string? TagValue { get; set; }
    public string? ForegroundColor { get; set; }
    public string? BackgroundColor { get; set; }
    public double? FontSize { get; set; }
    public double? CornerRadius { get; set; }
    public double? Height { get; set; }
    public double? Width { get; set; }
    public double? Spacing { get; set; }
    public double? Padding { get; set; }
    public double? Opacity { get; set; }
    public int? LineLimit { get; set; }
    public bool IsBold { get; set; }
    public bool IsItalic { get; set; }
    public string TextAlignment { get; set; } = "leading";
    public double? AnimationDurationMs { get; set; }
    public bool IsGlass { get; set; }
    public bool IgnoresSafeArea { get; set; }
    public string? BindingKey { get; set; }
    public string ConditionExpression { get; set; } = string.Empty;
    public string? CollectionKey { get; set; }
    public string ItemVariable { get; set; } = "item";
    public List<object?> InlineItems { get; } = new();
    public int? RangeStart { get; set; }
    public int? RangeEndExclusive { get; set; }
    public int GridItemCount { get; set; }
    public List<string> GradientColors { get; } = new();
    public string? StrokeColor { get; set; }
    public double? StrokeWidth { get; set; }
    public double? MinimumValue { get; set; }
    public double? MaximumValue { get; set; }
    public Dictionary<string, object?> LocalState { get; } = new(StringComparer.Ordinal);
    public PreviewNavigationContext? NavigationContext { get; set; }
    public List<string> ActionStatements { get; } = new();
    public PreviewStateStore? StateStore { get; set; }
    public List<UiNode> Children { get; } = new();
    public bool IsTabView => Type == "TabView";
}
internal sealed class PreviewNavigationContext
{
    private readonly Stack<UiNode?> _history = new();
    public UiNode? Current { get; private set; }

    public void Navigate(UiNode destination)
    {
        _history.Push(Current);
        Current = destination;
    }

    public void GoBack()
    {
        if (_history.Count > 0) Current = _history.Pop();
        else Current = null;
    }
}
