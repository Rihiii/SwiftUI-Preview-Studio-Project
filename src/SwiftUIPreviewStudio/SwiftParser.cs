namespace SwiftUIPreviewStudio;

internal sealed class SwiftParser
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "TabView", "NavigationStack", "NavigationSplitView", "NavigationView",
        "VStack", "HStack", "ZStack", "ScrollView", "List", "Form", "Section", "Group",
        "LazyVStack", "LazyHStack", "LazyVGrid", "LazyHGrid", "Grid", "GridRow",
        "ForEach", "GeometryReader", "Canvas", "TimelineView", "ViewThatFits",
        "DisclosureGroup", "GroupBox", "ControlGroup", "AnyLayout",
        "Text", "Button", "Label", "Image", "Spacer", "Divider", "RoundedRectangle",
        "Rectangle", "Circle", "Capsule", "Toggle", "TextField", "SecureField",
        "Slider", "ProgressView", "Picker", "ColorPicker", "Color",
        "LinearGradient", "RadialGradient", "AngularGradient", "AsyncImage",
        "DatePicker", "Stepper", "TextEditor", "NavigationLink", "Menu", "Link",
        "Gauge", "LabeledContent", "ContentUnavailableView", "EmptyView", "Table", "Map", "Chart", "AnyView", "Ellipse", "Path", "UnevenRoundedRectangle", "ShareLink", "EditButton"
    };

    private static readonly HashSet<string> Containers = new(StringComparer.Ordinal)
    {
        "TabView", "NavigationStack", "NavigationSplitView", "NavigationView",
        "VStack", "HStack", "ZStack", "ScrollView", "List", "Form", "Section", "Group",
        "LazyVStack", "LazyHStack", "LazyVGrid", "LazyHGrid", "Grid", "GridRow", "ForEach",
        "GeometryReader", "Canvas", "TimelineView", "ViewThatFits", "DisclosureGroup",
        "GroupBox", "ControlGroup", "AnyLayout", "Table", "Map", "Chart"
    };

    private readonly List<Token> _tokens;
    private int _index;

    public SwiftParser(string source) => _tokens = new SwiftLexer(source).Tokenize();

    public UiNode Parse()
    {
        // Prefer the primary View body instead of an earlier helper View.
        for (var i = 0; i + 4 < _tokens.Count; i++)
        {
            if (_tokens[i].Value == "var" && _tokens[i + 1].Value == "body" &&
                _tokens[i + 2].Value == ":" && _tokens[i + 3].Value == "some" &&
                _tokens[i + 4].Value == "View")
            {
                _index = i + 5;
                break;
            }
        }
        while (Current.Kind != TokenKind.End &&
               !(Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value)))
            _index++;
        if (Current.Kind == TokenKind.End)
            throw Error("対応しているSwiftUI Viewが見つかりません。Text / VStack / ZStack / TabViewなどを使用してください。");

        var root = ParseView();
        if (root.Type != "TabView")
        {
            var wrapper = new UiNode { Type = "VStack" };
            wrapper.Children.Add(root);
            return wrapper;
        }
        if (root.Children.Count == 0) throw Error("TabViewの中に画面がありません。");
        return root;
    }

    private UiNode ParseView()
    {
        var type = Expect(TokenKind.Identifier).Value;
        if (!Supported.Contains(type)) throw Error($"未対応のViewです: {type}");
        var node = new UiNode { Type = type };

        if (Match("("))
        {
            ReadArguments(node);
        }

        if (Match("{"))
        {
            if (Containers.Contains(type)) ParseChildrenInto(node);
            else SkipBalancedBlock();
        }

        ParseModifiers(node);
        return node;
    }

    private void ReadArguments(UiNode node)
    {
        int depth = 1;
        bool gotPrimaryString = false;
        while (!AtEnd && depth > 0)
        {
            if (Is("(")) { depth++; Advance(); continue; }
            if (Is(")")) { depth--; Advance(); continue; }
            if (depth == 1 && Current.Kind == TokenKind.String && !gotPrimaryString)
            {
                var value = Advance().Value;
                node.Text = value;
                gotPrimaryString = true;
                continue;
            }
            if (Current.Kind == TokenKind.Identifier && Current.Value is "systemName" or "systemImage")
            {
                Advance();
                Match(":");
                if (Current.Kind == TokenKind.String)
                    node.SystemImage = Advance().Value;
                continue;
            }
            if (Current.Kind == TokenKind.Identifier && Current.Value == "cornerRadius")
            {
                Advance();
                Match(":");
                if (double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var radius))
                {
                    node.CornerRadius = radius;
                    Advance();
                }
                continue;
            }
            Advance();
        }
    }

    private void ParseChildrenInto(UiNode parent)
    {
        // ViewBuilder bodies can contain nested control-flow blocks (if/else,
        // switch and availability checks). Parse nested braces recursively so
        // a closing brace belonging to an if-block does not terminate the
        // enclosing VStack/NavigationStack prematurely.
        while (!AtEnd && !Is("}"))
        {
            if (Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value))
            {
                parent.Children.Add(ParseView());
            }
            else if (Match("{"))
            {
                ParseNestedBuilderBlock(parent);
            }
            else
            {
                Advance();
            }
        }
        Expect("}");
    }

    private void ParseNestedBuilderBlock(UiNode parent)
    {
        while (!AtEnd && !Is("}"))
        {
            if (Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value))
            {
                parent.Children.Add(ParseView());
            }
            else if (Match("{"))
            {
                ParseNestedBuilderBlock(parent);
            }
            else
            {
                Advance();
            }
        }
        Expect("}");
    }

    private void ParseModifiers(UiNode node)
    {
        while (Match("."))
        {
            if (Current.Kind != TokenKind.Identifier) break;
            var modifier = Advance().Value;

            if (modifier == "tabItem" && Match("{"))
            {
                var label = FindLabelInBlock();
                node.TabTitle = label.Text;
                node.IconName = label.SystemImage;
                continue;
            }

            if (!Match("(")) continue;
            int depth = 1;
            while (!AtEnd && depth > 0)
            {
                if (Is("(")) { depth++; Advance(); continue; }
                if (Is(")")) { depth--; Advance(); continue; }

                if (Current.Kind == TokenKind.Identifier)
                {
                    var value = Current.Value;
                    if (value.Contains("Material", StringComparison.OrdinalIgnoreCase))
                        node.IsGlass = true;
                    if (value == "ultraThinMaterial" || value == "thinMaterial" ||
                        value == "regularMaterial" || value == "thickMaterial" || value == "ultraThickMaterial")
                        node.IsGlass = true;
                    if (value == "size" && PeekToken(1).Value == ":" &&
                        double.TryParse(PeekToken(2).Value, System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture, out var size))
                        node.FontSize = size;
                }

                if (modifier == "cornerRadius" && double.TryParse(Current.Value,
                    System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var corner))
                    node.CornerRadius = corner;

                Advance();
            }
        }
    }

    private UiNode FindLabelInBlock()
    {
        var label = new UiNode { Type = "Label", Text = "タブ", SystemImage = "circle" };
        while (!AtEnd && !Is("}"))
        {
            if (Is("Label"))
            {
                Advance();
                if (Match("(")) ReadArguments(label);
            }
            else Advance();
        }
        Expect("}");
        return label;
    }

    private void SkipBalancedBlock()
    {
        int depth = 1;
        while (!AtEnd && depth > 0)
        {
            if (Match("{")) depth++;
            else if (Match("}")) depth--;
            else Advance();
        }
    }

    private Token PeekToken(int offset)
        => _tokens[Math.Min(_index + offset, _tokens.Count - 1)];

    private Token Current => _tokens[Math.Min(_index, _tokens.Count - 1)];
    private bool AtEnd => Current.Kind == TokenKind.End;
    private Token Advance() { var token = Current; if (!AtEnd) _index++; return token; }
    private bool Is(string value) => Current.Value == value;
    private bool Match(string value) { if (!Is(value)) return false; Advance(); return true; }

    private Token Expect(TokenKind kind)
    {
        if (Current.Kind != kind) throw Error($"'{Current.Value}'の位置に構文エラーがあります。");
        return Advance();
    }

    private void Expect(string value)
    {
        if (!Match(value)) throw Error($"'{value}'が必要です（現在: '{Current.Value}'）。");
    }

    private FormatException Error(string message)
        => new($"{message} (位置: {Current.Position})");
}