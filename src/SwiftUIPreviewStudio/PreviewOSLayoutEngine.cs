namespace SwiftUIPreviewStudio;

internal readonly record struct PreviewOSSize(double Width, double Height);
internal readonly record struct PreviewOSRect(double X, double Y, double Width, double Height);

internal sealed record PreviewOSLayoutNode(
    UiNode Source,
    PreviewOSRect Frame,
    IReadOnlyList<PreviewOSLayoutNode> Children);

internal sealed record PreviewOSLayoutSnapshot(
    string DeviceName,
    PreviewOSSize ScreenSize,
    PreviewOSRect SafeAreaFrame,
    PreviewOSLayoutNode Root,
    int NodeCount);

/// <summary>
/// A platform-independent layout pass for the preview runtime.
/// Coordinates are logical points, not WPF pixels or physical device pixels.
/// </summary>
internal sealed class PreviewOSLayoutEngine
{
    private static readonly HashSet<string> VerticalContainers = new(StringComparer.Ordinal)
    {
        "VStack", "ScrollView", "NavigationStack", "NavigationView", "NavigationSplitView",
        "List", "Form", "Section", "LazyVStack", "Grid", "Group", "CustomView",
        "GeometryReader", "ViewThatFits", "DisclosureGroup", "GroupBox", "ControlGroup"
    };

    private static readonly HashSet<string> HorizontalContainers = new(StringComparer.Ordinal)
    {
        "HStack", "LazyHStack", "GridRow"
    };

    public PreviewOSLayoutSnapshot Layout(UiNode root, PreviewOSDeviceProfile device, int selectedTabIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(device);

        // SwiftParser adds a one-child VStack as a neutral host wrapper for
        // non-TabView roots. Remove it before resolving device insets.
        var effectiveRoot = root.Type == "VStack" && root.Children.Count == 1
            ? root.Children[0]
            : root;
        var hasSystemTabBar = effectiveRoot.Type == "TabView" && effectiveRoot.Children.Count > 0;
        if (hasSystemTabBar)
            effectiveRoot = effectiveRoot.Children[Math.Clamp(selectedTabIndex, 0, effectiveRoot.Children.Count - 1)];
        if (effectiveRoot.Type == "Conditional")
            effectiveRoot = ResolveConditional(effectiveRoot) ?? effectiveRoot;

        var insets = effectiveRoot.IgnoresSafeArea
            ? new PreviewOSSafeAreaInsets(0, 0, 0, 0)
            : device.SafeArea;
        if (hasSystemTabBar && !effectiveRoot.IgnoresSafeArea)
            insets = insets with { Bottom = insets.Bottom + PreviewOSSystemCompositor.TabBarHeight };
        var safeFrame = new PreviewOSRect(
            insets.Left,
            insets.Top,
            Math.Max(0, device.WidthPoints - insets.Left - insets.Right),
            Math.Max(0, device.HeightPoints - insets.Top - insets.Bottom));

        var fullScreenFrame = new PreviewOSRect(0, 0, device.WidthPoints, device.HeightPoints);
        var rootLayout = Arrange(effectiveRoot, safeFrame, fullScreenFrame, isRoot: true);
        var count = CountNodes(rootLayout);

        return new PreviewOSLayoutSnapshot(
            device.Name,
            new PreviewOSSize(device.WidthPoints, device.HeightPoints),
            safeFrame,
            rootLayout,
            count);
    }

    private static PreviewOSLayoutNode Arrange(
        UiNode node,
        PreviewOSRect available,
        PreviewOSRect fullScreen,
        bool isRoot = false)
    {
        var padding = Math.Max(0, node.Padding ?? 0);
        var content = new PreviewOSRect(
            available.X + padding,
            available.Y + padding,
            Math.Max(0, available.Width - padding * 2),
            Math.Max(0, available.Height - padding * 2));

        var measured = Measure(node, content.Width, content.Height);
        var width = node.Width is double fixedWidth
            ? Math.Max(0, fixedWidth)
            : isRoot || node.IgnoresSafeArea || IsContainer(node.Type) ? content.Width : Math.Min(content.Width, measured.Width);
        var height = node.Height is double fixedHeight
            ? Math.Max(0, fixedHeight)
            : isRoot || node.IgnoresSafeArea ? content.Height : Math.Min(content.Height, measured.Height);

        var frame = new PreviewOSRect(available.X, available.Y, width + padding * 2, height + padding * 2);
        var childArea = new PreviewOSRect(content.X, content.Y, width, height);
        var children = ArrangeChildren(node, childArea, fullScreen);

        return new PreviewOSLayoutNode(node, frame, children);
    }

    private static IReadOnlyList<PreviewOSLayoutNode> ArrangeChildren(
        UiNode node,
        PreviewOSRect area,
        PreviewOSRect fullScreen)
    {
        var activeChildren = GetActiveChildren(node).ToArray();
        if (activeChildren.Length == 0) return Array.Empty<PreviewOSLayoutNode>();

        if (node.Type == "ZStack")
        {
            return activeChildren
                .Select(child => Arrange(child, child.IgnoresSafeArea ? fullScreen : area, fullScreen))
                .ToArray();
        }

        var horizontal = HorizontalContainers.Contains(node.Type) ||
            node.Type is "LazyHGrid";
        var spacing = Math.Max(0, node.Spacing ?? 8);
        var measured = activeChildren.Select(child => Measure(child, area.Width, area.Height)).ToArray();
        var spacerCount = activeChildren.Count(child => child.Type == "Spacer");

        if (horizontal)
        {
            var fixedWidth = measured.Where((_, index) => activeChildren[index].Type != "Spacer")
                .Sum(size => size.Width) + spacing * Math.Max(0, activeChildren.Length - 1);
            var spacerWidth = spacerCount == 0 ? 0 : Math.Max(0, area.Width - fixedWidth) / spacerCount;
            var x = area.X;
            var results = new List<PreviewOSLayoutNode>(activeChildren.Length);
            for (var index = 0; index < activeChildren.Length; index++)
            {
                var child = activeChildren[index];
                var childWidth = child.Type == "Spacer" ? spacerWidth : Math.Min(area.Width, measured[index].Width);
                var childHeight = Math.Min(area.Height, measured[index].Height);
                var childArea = child.IgnoresSafeArea
                    ? fullScreen
                    : new PreviewOSRect(x, area.Y, childWidth, childHeight);
                results.Add(Arrange(child, childArea, fullScreen));
                x += childWidth + spacing;
            }
            return results;
        }
        else
        {
            var fixedHeight = measured.Where((_, index) => activeChildren[index].Type != "Spacer")
                .Sum(size => size.Height) + spacing * Math.Max(0, activeChildren.Length - 1);
            var spacerHeight = spacerCount == 0 ? 0 : Math.Max(0, area.Height - fixedHeight) / spacerCount;
            var y = area.Y;
            var results = new List<PreviewOSLayoutNode>(activeChildren.Length);
            for (var index = 0; index < activeChildren.Length; index++)
            {
                var child = activeChildren[index];
                var childHeight = child.Type == "Spacer" ? spacerHeight : Math.Min(area.Height, measured[index].Height);
                var childWidth = IsContainer(child.Type) ? area.Width : Math.Min(area.Width, measured[index].Width);
                var childArea = child.IgnoresSafeArea
                    ? fullScreen
                    : new PreviewOSRect(area.X, y, childWidth, childHeight);
                results.Add(Arrange(child, childArea, fullScreen));
                y += childHeight + spacing;
            }
            return results;
        }
    }

    private static IEnumerable<UiNode> GetActiveChildren(UiNode node)
    {
        if (node.Type == "NavigationStack" && node.NavigationContext?.Current is UiNode destination)
        {
            yield return destination;
            yield break;
        }

        if (node.Type == "Conditional")
        {
            var branch = node.StateStore?.EvaluateCondition(node.ConditionExpression) == true ? 0 : 1;
            if (branch < node.Children.Count) yield return node.Children[branch];
            yield break;
        }

        if (node.Type == "ForEach")
        {
            IReadOnlyList<object?> items = node.InlineItems;
            if (items.Count == 0 && node.RangeStart is int start &&
                node.RangeEndExclusive is int end && end > start)
                items = Enumerable.Range(start, Math.Min(end - start, 500)).Cast<object?>().ToArray();
            else if (items.Count == 0 && node.CollectionKey is not null &&
                node.StateStore?.TryGetCollection(node.CollectionKey, out var values) == true)
                items = values;

            if (items.Count == 0)
            {
                foreach (var child in node.Children) yield return child;
                yield break;
            }

            object? previousItem = null;
            var hadPreviousItem = node.StateStore is not null &&
                node.StateStore.TryGet(node.ItemVariable, out previousItem);
            foreach (var item in items)
            {
                node.StateStore?.Set(node.ItemVariable, item);
                foreach (var child in node.Children) yield return child;
            }

            if (node.StateStore is not null)
            {
                if (hadPreviousItem) node.StateStore.Set(node.ItemVariable, previousItem);
                else node.StateStore.Remove(node.ItemVariable);
            }
            yield break;
        }

        foreach (var child in node.Children) yield return child;
    }

    private static UiNode? ResolveConditional(UiNode node)
    {
        if (node.Children.Count == 0) return null;
        var branch = node.StateStore?.EvaluateCondition(node.ConditionExpression) == true ? 0 : 1;
        return branch < node.Children.Count ? node.Children[branch] : null;
    }

    private static PreviewOSSize Measure(UiNode node, double availableWidth, double availableHeight)
    {
        var padding = Math.Max(0, node.Padding ?? 0);
        var innerWidth = Math.Max(0, availableWidth - padding * 2);
        var innerHeight = Math.Max(0, availableHeight - padding * 2);

        double width;
        double height;
        if (node.Children.Count > 0)
        {
            var measureChildren = GetActiveChildren(node).ToArray();
            var childSizes = measureChildren.Select(child => Measure(child, innerWidth, innerHeight)).ToArray();
            if (node.Type == "ZStack")
            {
                width = childSizes.Length == 0 ? 0 : childSizes.Max(size => size.Width);
                height = childSizes.Length == 0 ? 0 : childSizes.Max(size => size.Height);
            }
            else if (HorizontalContainers.Contains(node.Type) || node.Type == "LazyHGrid")
            {
                width = childSizes.Sum(size => size.Width) +
                    Math.Max(0, measureChildren.Length - 1) * Math.Max(0, node.Spacing ?? 8);
                height = childSizes.Length == 0 ? 0 : childSizes.Max(size => size.Height);
            }
            else
            {
                width = childSizes.Length == 0 ? 0 : childSizes.Max(size => size.Width);
                height = childSizes.Sum(size => size.Height) +
                    Math.Max(0, measureChildren.Length - 1) * Math.Max(0, node.Spacing ?? 8);
            }
        }
        else
        {
            var font = Math.Max(8, node.FontSize ?? 16);
            switch (node.Type)
            {
                case "Text":
                case "Label":
                    var text = node.StateStore?.ResolveText(node.Text) ?? node.Text;
                    var estimatedLineWidth = Math.Max(1, innerWidth);
                    var charsPerLine = Math.Max(1, (int)(estimatedLineWidth / (font * 0.52)));
                    var lineCount = Math.Max(1, (int)Math.Ceiling(Math.Max(1, text.Length) / (double)charsPerLine));
                    if (node.LineLimit is int limit) lineCount = Math.Min(lineCount, Math.Max(1, limit));
                    width = Math.Min(innerWidth, Math.Max(font * 1.5, Math.Min(text.Length, charsPerLine) * font * 0.52));
                    height = lineCount * font * 1.65;
                    break;
                case "Button":
                case "Toggle":
                case "TextField":
                case "SecureField":
                case "Picker":
                case "DatePicker":
                case "Stepper":
                case "Slider":
                case "TextEditor":
                    width = innerWidth;
                    height = node.Type == "TextEditor" ? 96 : 44;
                    break;
                case "Image":
                    width = 36;
                    height = 36;
                    break;
                case "Spacer":
                case "EmptyView":
                    width = 0;
                    height = 0;
                    break;
                case "Divider":
                    width = innerWidth;
                    height = 1;
                    break;
                case "Circle":
                case "Ellipse":
                case "Capsule":
                case "RoundedRectangle":
                case "Rectangle":
                case "UnevenRoundedRectangle":
                    width = node.Width ?? Math.Min(innerWidth, 120);
                    height = node.Height ?? 80;
                    break;
                default:
                    width = Math.Min(innerWidth, 120);
                    height = 40;
                    break;
            }
        }

        return new PreviewOSSize(
            Math.Min(availableWidth, Math.Max(0, node.Width ?? width + padding * 2)),
            Math.Min(availableHeight, Math.Max(0, node.Height ?? height + padding * 2)));
    }

    private static bool IsContainer(string type)
        => type is "ZStack" or "TabView" or "ForEach" or "Conditional" ||
           VerticalContainers.Contains(type) || HorizontalContainers.Contains(type) ||
           type is "LazyVGrid" or "LazyHGrid" or "GridRow";

    private static int CountNodes(PreviewOSLayoutNode node)
        => 1 + node.Children.Sum(CountNodes);
}
