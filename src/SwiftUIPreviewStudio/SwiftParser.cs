namespace SwiftUIPreviewStudio;

internal sealed class SwiftParser
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
    {
        "TabView", "NavigationStack", "NavigationSplitView", "NavigationView",
        "VStack", "HStack", "ZStack", "ScrollView", "List", "Form", "Section", "Group",
        "LazyVStack", "LazyHStack", "LazyVGrid", "LazyHGrid", "Grid", "GridRow",
        "ForEach", "GeometryReader", "Canvas", "TimelineView", "ViewThatFits", "Picker",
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
        "LazyVStack", "LazyHStack", "LazyVGrid", "LazyHGrid", "Grid", "GridRow", "ForEach", "Picker",
        "GeometryReader", "Canvas", "TimelineView", "ViewThatFits", "DisclosureGroup",
        "GroupBox", "ControlGroup", "AnyLayout", "Table", "Map", "Chart"
    };

    private readonly string _source;
    private readonly List<Token> _tokens;
    private readonly PreviewStateStore _stateStore = new();
    private readonly Dictionary<string, int> _customViewBodies = new(StringComparer.Ordinal);
    private readonly HashSet<string> _expandingCustomViews = new(StringComparer.Ordinal);
    private int _index;
    private PreviewNavigationContext? _activeNavigationContext;

    public SwiftParser(string source)
    {
        _source = source ?? string.Empty;
        _tokens = new SwiftLexer(_source).Tokenize();
        ParseStateDeclarations();
        IndexCustomViews();
    }

    private void ParseStateDeclarations()
    {
        for (var i = 0; i + 5 < _tokens.Count; i++)
        {
            if (_tokens[i].Value != "@" || _tokens[i + 1].Value != "State") continue;
            var cursor = i + 2;
            while (cursor < _tokens.Count && _tokens[cursor].Value != "var" &&
                   _tokens[cursor].Value != "{" && _tokens[cursor].Kind != TokenKind.End)
                cursor++;
            if (cursor + 3 >= _tokens.Count || _tokens[cursor].Value != "var") continue;
            var name = _tokens[cursor + 1].Value;
            if (_tokens[cursor + 2].Value != "=") continue;
            var literal = _tokens[cursor + 3];
            if (literal.Value == "[")
            {
                var values = new List<object?>();
                for (var itemIndex = cursor + 4; itemIndex < _tokens.Count && _tokens[itemIndex].Value != "]"; itemIndex++)
                {
                    var item = _tokens[itemIndex];
                    if (item.Value == "," || item.Value == ".") continue;
                    object? itemValue = item.Kind switch
                    {
                        TokenKind.String => item.Value,
                        TokenKind.Number when int.TryParse(item.Value, out var integer) => integer,
                        TokenKind.Number when double.TryParse(item.Value, System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture, out var real) => real,
                        TokenKind.Identifier when item.Value == "true" => true,
                        TokenKind.Identifier when item.Value == "false" => false,
                        _ => null
                    };
                    if (itemValue is not null) values.Add(itemValue);
                }
                _stateStore.Set(name, values);
                continue;
            }
            object? value = literal.Kind switch
            {
                TokenKind.String => literal.Value,
                TokenKind.Number when int.TryParse(literal.Value, out var integer) => integer,
                TokenKind.Number when double.TryParse(literal.Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var real) => real,
                TokenKind.Identifier when literal.Value == "true" => true,
                TokenKind.Identifier when literal.Value == "false" => false,
                _ => null
            };
            if (value is not null) _stateStore.Set(name, value);
        }
    }

    private void IndexCustomViews()
    {
        for (var i = 0; i + 2 < _tokens.Count; i++)
        {
            if (_tokens[i].Value != "struct" || _tokens[i + 1].Kind != TokenKind.Identifier) continue;

            var name = _tokens[i + 1].Value;
            var headerEnd = i + 2;
            while (headerEnd < _tokens.Count && _tokens[headerEnd].Value != "{" &&
                   _tokens[headerEnd].Kind != TokenKind.End)
                headerEnd++;
            if (headerEnd >= _tokens.Count || !_tokens.Skip(i + 2).Take(headerEnd - i - 2)
                    .Any(token => token.Value == "View"))
                continue;

            var depth = 1;
            for (var j = headerEnd + 1; j + 5 < _tokens.Count && depth > 0; j++)
            {
                if (_tokens[j].Value == "var" && _tokens[j + 1].Value == "body" &&
                    _tokens[j + 2].Value == ":" && _tokens[j + 3].Value == "some" &&
                    _tokens[j + 4].Value == "View" && _tokens[j + 5].Value == "{")
                {
                    _customViewBodies[name] = j + 6;
                    break;
                }

                if (_tokens[j].Value == "{") depth++;
                else if (_tokens[j].Value == "}") depth--;
            }
        }
    }

    private bool IsKnownViewType(string name)
        => Supported.Contains(name) || _customViewBodies.ContainsKey(name);

    private List<string> ReadActionStatements(int openingBracePosition)
    {
        var statements = new List<string>();
        if (openingBracePosition < 0 || openingBracePosition >= _source.Length ||
            _source[openingBracePosition] != '{')
            return statements;

        var bodyStart = openingBracePosition + 1;
        var position = bodyStart;
        var depth = 1;

        while (position < _source.Length && depth > 0)
        {
            var current = _source[position];

            if (current == '/' && position + 1 < _source.Length && _source[position + 1] == '/')
            {
                position += 2;
                while (position < _source.Length && _source[position] != '\n') position++;
                continue;
            }

            if (current == '/' && position + 1 < _source.Length && _source[position + 1] == '*')
            {
                position += 2;
                var commentDepth = 1;
                while (position < _source.Length && commentDepth > 0)
                {
                    if (position + 1 < _source.Length && _source[position] == '/' && _source[position + 1] == '*')
                    {
                        commentDepth++;
                        position += 2;
                    }
                    else if (position + 1 < _source.Length && _source[position] == '*' && _source[position + 1] == '/')
                    {
                        commentDepth--;
                        position += 2;
                    }
                    else position++;
                }
                continue;
            }

            if (current == '"')
            {
                var multiline = position + 2 < _source.Length &&
                    _source[position + 1] == '"' && _source[position + 2] == '"';
                var delimiterLength = multiline ? 3 : 1;
                position += delimiterLength;
                while (position < _source.Length)
                {
                    if (multiline
                        ? position + 2 < _source.Length && _source[position] == '"' &&
                          _source[position + 1] == '"' && _source[position + 2] == '"'
                        : _source[position] == '"')
                    {
                        position += delimiterLength;
                        break;
                    }

                    if (_source[position] == '\\' && position + 1 < _source.Length)
                        position += 2;
                    else
                        position++;
                }
                continue;
            }

            if (current == '{') depth++;
            else if (current == '}') depth--;
            if (depth > 0) position++;
        }

        if (depth != 0) throw Error("Buttonアクションの閉じ括弧が見つかりません。");

        var body = _source[bodyStart..position];
        statements.AddRange(System.Text.RegularExpressions.Regex.Split(body, @"[\r\n;]+")
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith("//", StringComparison.Ordinal)));

        while (!AtEnd && Current.Position < position) Advance();
        if (Is("}")) Advance();
        return statements;
    }

    public UiNode Parse()
    {
        // Prefer ContentView.body when present; otherwise use the last body
        // declaration so helper views declared earlier do not steal the preview.
        var preferredStart = -1;
        for (var i = 0; i + 1 < _tokens.Count; i++)
            if (_tokens[i].Value == "struct" && _tokens[i + 1].Value == "ContentView")
                preferredStart = i + 2;

        var bodyCandidates = new List<int>();
        for (var i = Math.Max(0, preferredStart); i + 4 < _tokens.Count; i++)
        {
            if (_tokens[i].Value == "var" && _tokens[i + 1].Value == "body" &&
                _tokens[i + 2].Value == ":" && _tokens[i + 3].Value == "some" &&
                _tokens[i + 4].Value == "View")
                bodyCandidates.Add(i + 5);
        }
        if (bodyCandidates.Count > 0) _index = bodyCandidates[0];
        else if (preferredStart < 0)
        {
            for (var i = 0; i + 4 < _tokens.Count; i++)
                if (_tokens[i].Value == "var" && _tokens[i + 1].Value == "body" &&
                    _tokens[i + 2].Value == ":" && _tokens[i + 3].Value == "some" &&
                    _tokens[i + 4].Value == "View")
                    bodyCandidates.Add(i + 5);
            if (bodyCandidates.Count > 0) _index = bodyCandidates[^1];
        }
        while (Current.Kind != TokenKind.End &&
               !(Current.Kind == TokenKind.Identifier && IsKnownViewType(Current.Value)))
            _index++;
        if (Current.Kind == TokenKind.End)
            throw Error("対応しているSwiftUI Viewが見つかりません。Text / VStack / ZStack / TabViewなどを使用してください。");

        var root = ParseView();
        if (root.Type != "TabView")
        {
            var wrapper = new UiNode { Type = "VStack", StateStore = _stateStore };
            wrapper.Children.Add(root);
            return wrapper;
        }
        if (root.Children.Count == 0) throw Error("TabViewの中に画面がありません。");
        return root;
    }

    private UiNode ParseView()
    {
        var type = Expect(TokenKind.Identifier).Value;
        var isCustomView = !Supported.Contains(type) && _customViewBodies.ContainsKey(type);
        if (!Supported.Contains(type) && !isCustomView) throw Error($"未対応のViewです: {type}");
        var previousNavigationContext = _activeNavigationContext;
        if (type == "NavigationStack") _activeNavigationContext = new PreviewNavigationContext();
        var node = new UiNode
        {
            Type = type,
            StateStore = _stateStore,
            NavigationContext = _activeNavigationContext
        };

        if (Match("("))
        {
            ReadArguments(node);
        }

        if (isCustomView)
        {
            if (!_expandingCustomViews.Add(type))
                throw Error($"カスタムViewの再帰参照を検出しました: {type}");
            var callerIndex = _index;
            _index = _customViewBodies[type];
            while (Current.Kind != TokenKind.End && !IsKnownViewType(Current.Value)) Advance();
            if (Current.Kind == TokenKind.End)
            {
                _index = callerIndex;
                _expandingCustomViews.Remove(type);
                throw Error($"カスタムViewのbodyを読み取れません: {type}");
            }
            var expanded = ParseView();
            _index = callerIndex;
            _expandingCustomViews.Remove(type);
            var customWrapper = new UiNode
            {
                Type = "CustomView",
                StateStore = _stateStore,
                NavigationContext = _activeNavigationContext
            };
            foreach (var argument in node.LocalState)
                customWrapper.LocalState[argument.Key] = argument.Value;
            customWrapper.Children.Add(expanded);
            ParseModifiers(customWrapper);
            return customWrapper;
        }

        if (Match("{"))
        {
            if (type == "ForEach")
            {
                if (Current.Kind == TokenKind.Identifier && Current.Value != "in")
                    node.ItemVariable = Advance().Value;
                while (!AtEnd && !Is("in") && !Is("}")) Advance();
                if (Match("in")) ParseChildrenInto(node);
                else throw Error("ForEach closure must declare an item variable followed by 'in'.");
            }
            else if (Containers.Contains(type)) ParseChildrenInto(node);
            else if (type == "Button")
            {
                node.ActionStatements.AddRange(ReadActionStatements(_tokens[_index - 1].Position));
                if (Match("label"))
                {
                    Match(":");
                    if (Match("{")) ParseChildrenInto(node);
                }
            }
            else if (type == "NavigationLink")
            {
                var destination = ParseNavigationDestination();
                if (destination is not null) node.Children.Add(destination);
                if (Match("label"))
                {
                    Match(":");
                    if (Match("{"))
                    {
                        var labelNode = new UiNode { Type = "VStack", StateStore = _stateStore };
                        ParseChildrenInto(labelNode);
                        node.Children.Add(labelNode);
                    }
                }
            }
            else SkipBalancedBlock();
        }

        ParseModifiers(node);
        if (type == "NavigationStack") _activeNavigationContext = previousNavigationContext;
        return node;
    }

    private UiNode? ParseNavigationDestination()
    {
        UiNode? destination = null;
        while (!AtEnd && !Is("}"))
        {
            if (destination is null && Current.Kind == TokenKind.Identifier && IsKnownViewType(Current.Value))
            {
                destination = ParseView();
                continue;
            }
            Advance();
        }
        Expect("}");
        return destination;
    }

    private void ReadArguments(UiNode node)
    {
        int depth = 1;
        bool gotPrimaryString = false;
        while (!AtEnd && depth > 0)
        {
            if (Is("(")) { depth++; Advance(); continue; }
            if (Is(")")) { depth--; Advance(); continue; }
            if (depth == 1 && node.Type is "LazyVGrid" or "LazyHGrid" &&
                Current.Kind == TokenKind.Identifier && Current.Value == "GridItem")
            {
                node.GridItemCount++;
                Advance();
                continue;
            }
            if (depth == 1 && node.Type is "LinearGradient" or "RadialGradient" or "AngularGradient" &&
                Current.Kind == TokenKind.Identifier)
            {
                var gradientColor = MapColor(Current.Value);
                if (gradientColor is not null) node.GradientColors.Add(gradientColor);
            }
            if (depth == 1 && Current.Kind == TokenKind.String && !gotPrimaryString)
            {
                var value = Advance().Value;
                node.Text = value;
                gotPrimaryString = true;
                continue;
            }
            if (depth == 1 && node.Type == "Picker" && Current.Value == "label")
            {
                Advance();
                Match(":");
                if (Current.Value == "Text")
                {
                    Advance();
                    if (Match("("))
                    {
                        if (Current.Kind == TokenKind.String) node.Text = Advance().Value;
                        while (!AtEnd && !Is(")")) Advance();
                        Match(")");
                    }
                }
                continue;
            }
            if (depth == 1 && Current.Kind == TokenKind.Identifier &&
                Current.Value is "minimum" or "maximum" or "total")
            {
                var key = Advance().Value;
                Match(":");
                if (double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var numericValue))
                {
                    if (key == "minimum") node.MinimumValue = numericValue;
                    else if (key == "maximum" || key == "total") node.MaximumValue = numericValue;
                    Advance();
                }
                continue;
            }
            if (depth == 1 && Current.Value == "in" && PeekToken(1).Value == ":")
            {
                Advance();
                Advance();
                if (Current.Kind == TokenKind.Number &&
                    double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var lowerBound))
                {
                    node.MinimumValue = lowerBound;
                    Advance();
                    while (!AtEnd && !Is("...") && !(Is(".") && PeekToken(1).Value == "." && PeekToken(2).Value == "."))
                        Advance();
                    if (Is(".") && PeekToken(1).Value == "." && PeekToken(2).Value == ".")
                    {
                        Advance(); Advance(); Advance();
                        if (Current.Kind == TokenKind.Number &&
                            double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out var upperBound))
                        {
                            node.MaximumValue = upperBound;
                            Advance();
                        }
                    }
                }
                continue;
            }
            if (depth == 1 && node.Type == "ProgressView" &&
                Current.Value == "value" && PeekToken(1).Value == ":" &&
                PeekToken(2).Kind == TokenKind.Identifier)
            {
                Advance();
                Advance();
                node.BindingKey = Advance().Value;
                continue;
            }
            if (depth == 1 && node.Type == "Button" &&
                Current.Value == "action" && PeekToken(1).Value == ":" && PeekToken(2).Value == "{")
            {
                Advance();
                Advance();
                var actionBrace = Advance();
                node.ActionStatements.AddRange(ReadActionStatements(actionBrace.Position));
                continue;
            }
            if (depth == 1 && node.Type == "Button" &&
                Current.Value == "label" && PeekToken(1).Value == ":" && PeekToken(2).Value == "{")
            {
                Advance();
                Advance();
                Advance();
                ParseChildrenInto(node);
                continue;
            }
            if (depth == 1 && Is("$") && PeekToken(1).Kind == TokenKind.Identifier)
            {
                Advance();
                node.BindingKey = Advance().Value;
                continue;
            }
            if (depth == 1 && !Supported.Contains(node.Type) &&
                Current.Kind == TokenKind.Identifier && PeekToken(1).Value == ":")
            {
                var argumentName = Advance().Value;
                Advance();
                if (Current.Kind == TokenKind.String)
                    node.LocalState[argumentName] = Advance().Value;
                else if (Current.Kind == TokenKind.Number &&
                    double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out var argumentNumber))
                {
                    node.LocalState[argumentName] = int.TryParse(Current.Value, out var argumentInteger)
                        ? (object)argumentInteger : argumentNumber;
                    Advance();
                }
                else if (Current.Value is "true" or "false")
                    node.LocalState[argumentName] = Advance().Value == "true";
                gotPrimaryString = true;
                continue;
            }
            if (depth == 1 && node.Type == "ForEach" &&
                Current.Kind == TokenKind.Number && PeekToken(1).Value == "." &&
                PeekToken(2).Value == "." && PeekToken(3).Value == "<" &&
                PeekToken(4).Kind == TokenKind.Number &&
                int.TryParse(Current.Value, out var rangeStart) &&
                int.TryParse(PeekToken(4).Value, out var rangeEnd))
            {
                node.RangeStart = rangeStart;
                node.RangeEndExclusive = rangeEnd;
                for (var skip = 0; skip < 5; skip++) Advance();
                continue;
            }
            if (depth == 1 && node.Type == "ForEach" && node.CollectionKey is null &&
                Current.Kind == TokenKind.Identifier && Current.Value != "id")
            {
                node.CollectionKey = Advance().Value;
                continue;
            }
            if (depth == 1 && node.Type == "ForEach" && Is("["))
            {
                Advance();
                while (!AtEnd && !Is("]"))
                {
                    var item = Advance();
                    object? value = item.Kind switch
                    {
                        TokenKind.String => item.Value,
                        TokenKind.Number when int.TryParse(item.Value, out var integer) => integer,
                        TokenKind.Number when double.TryParse(item.Value, System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture, out var real) => real,
                        _ => null
                    };
                    if (value is not null) node.InlineItems.Add(value);
                }
                Match("]");
                continue;
            }
            if (depth == 1 && node.Type == "Text" && !gotPrimaryString &&
                Current.Kind == TokenKind.Identifier && PeekToken(1).Value != ":")
            {
                var expressionStart = Current.Position;
                var lastPosition = expressionStart;
                while (!AtEnd && !Is(",") && !Is(")"))
                {
                    lastPosition = Current.Position + Current.Value.Length;
                    Advance();
                }
                node.Text = _source[expressionStart..Math.Min(lastPosition, _source.Length)].Trim();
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
            if (Current.Kind == TokenKind.Identifier && Current.Value is "cornerRadius" or "spacing" or "width" or "height")
            {
                var key = Advance().Value;
                Match(":");
                if (double.TryParse(Current.Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var number))
                {
                    if (key == "cornerRadius") node.CornerRadius = number;
                    else if (key == "spacing") node.Spacing = number;
                    else if (key == "width") node.Width = number;
                    else if (key == "height") node.Height = number;
                    Advance();
                }
                continue;
            }
            Advance();
        }
    }

    private UiNode ParseConditional()
    {
        Expect("if");
        var start = Current.Position;
        while (!AtEnd && !Is("{")) Advance();
        var end = Current.Position;
        var condition = start <= end && end <= _source.Length ? _source[start..end].Trim() : string.Empty;
        Expect("{");
        var conditional = new UiNode { Type = "Conditional", ConditionExpression = condition, StateStore = _stateStore };
        var trueBranch = new UiNode { Type = "VStack", StateStore = _stateStore };
        ParseChildrenInto(trueBranch);
        conditional.Children.Add(trueBranch);
        if (Match("else"))
        {
            if (Is("if")) conditional.Children.Add(ParseConditional());
            else if (Match("{"))
            {
                var falseBranch = new UiNode { Type = "VStack", StateStore = _stateStore };
                ParseChildrenInto(falseBranch);
                conditional.Children.Add(falseBranch);
            }
        }
        ParseModifiers(conditional);
        return conditional;
    }

    private void ParseChildrenInto(UiNode parent)
    {
        // ViewBuilder bodies can contain nested control-flow blocks (if/else,
        // switch and availability checks). Parse nested braces recursively so
        // a closing brace belonging to an if-block does not terminate the
        // enclosing VStack/NavigationStack prematurely.
        while (!AtEnd && !Is("}"))
        {
            if (Is("if"))
            {
                parent.Children.Add(ParseConditional());
            }
            else if (Current.Kind == TokenKind.Identifier && IsKnownViewType(Current.Value))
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
            if (Is("if"))
            {
                parent.Children.Add(ParseConditional());
            }
            else if (Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value))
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
            if (modifier == "ignoresSafeArea") node.IgnoresSafeArea = true;
            if (modifier == "bold") node.IsBold = true;
            if (modifier == "italic") node.IsItalic = true;
            if (modifier == "tabItem" && Match("{"))
            {
                var label = FindLabelInBlock();
                node.TabTitle = label.Text;
                node.IconName = label.SystemImage;
                continue;
            }
            if (!Match("(")) continue;
            var depth = 1;
            var args = new List<Token>();
            while (!AtEnd && depth > 0)
            {
                if (Is("(")) { depth++; args.Add(Advance()); continue; }
                if (Is(")")) { depth--; if (depth > 0) args.Add(Advance()); else Advance(); continue; }
                args.Add(Advance());
            }
            var ids = args.Where(t => t.Kind == TokenKind.Identifier).Select(t => t.Value).ToList();
            if (modifier == "tag")
                node.TagValue = args.FirstOrDefault(token => token.Kind == TokenKind.String).Value ?? node.TagValue;
            var nums = args.Where(t => t.Kind == TokenKind.Number &&
                double.TryParse(t.Value, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
                .Select(t => double.Parse(t.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();

            if (modifier is "bold" || ids.Contains("bold") || ids.Contains("semibold") || ids.Contains("heavy"))
                node.IsBold = true;
            if (modifier == "italic" || ids.Contains("italic"))
                node.IsItalic = true;
            if (modifier == "fontWeight")
                node.IsBold = ids.Any(value => value is "semibold" or "bold" or "heavy" or "black");
            if (modifier == "multilineTextAlignment")
                node.TextAlignment = ids.FirstOrDefault(value => value is "leading" or "center" or "trailing") ?? node.TextAlignment;
            if (modifier == "animation")
                node.AnimationDurationMs = nums.Count > 0 ? Math.Clamp(nums[0] * 1000, 60, 2000) : 220;
            if (modifier == "transition")
                node.AnimationDurationMs ??= 180;
            if (modifier == "padding")
                node.Padding = nums.Count > 0 ? nums[0] : 16;
            if (modifier == "clipShape" && nums.Count > 0)
                node.CornerRadius = nums[0];

            if (modifier == "fill")
            {
                node.BackgroundColor = ids.Select(MapColor).FirstOrDefault(x => x != null) ?? node.BackgroundColor;
            }
            if (modifier == "stroke")
            {
                node.StrokeColor = ids.Select(MapColor).FirstOrDefault(x => x != null) ?? node.StrokeColor;
                if (nums.Count > 0) node.StrokeWidth = nums[0];
            }
            if (modifier is "foregroundColor" or "foregroundStyle" or "tint")
                node.ForegroundColor = ids.Select(MapColor).FirstOrDefault(x => x != null) ?? node.ForegroundColor;
            if (modifier == "background")
            {
                node.BackgroundColor = ids.Select(MapColor).FirstOrDefault(x => x != null) ?? node.BackgroundColor;
                if (ids.Any(v => v.Contains("Material", StringComparison.OrdinalIgnoreCase))) node.IsGlass = true;
            }
            if (modifier == "font")
            {
                if (nums.Count > 0) node.FontSize = nums[0];
                else if (ids.Contains("largeTitle")) node.FontSize = 34;
                else if (ids.Contains("title")) node.FontSize = 28;
                else if (ids.Contains("title2")) node.FontSize = 22;
                else if (ids.Contains("title3")) node.FontSize = 20;
                else if (ids.Contains("headline")) node.FontSize = 17;
                else if (ids.Contains("subheadline")) node.FontSize = 15;
                else if (ids.Contains("caption")) node.FontSize = 12;
                else if (ids.Contains("footnote")) node.FontSize = 13;
            }
            if (modifier == "cornerRadius" && nums.Count > 0) node.CornerRadius = nums[0];
            if (modifier == "opacity" && nums.Count > 0) node.Opacity = Math.Clamp(nums[0], 0, 1);
            if (modifier == "frame")
            {
                for (var i = 0; i + 2 < args.Count; i++)
                {
                    if (args[i].Value == "width" && args[i + 1].Value == ":" &&
                        double.TryParse(args[i + 2].Value, out var width)) node.Width = width;
                    if (args[i].Value == "height" && args[i + 1].Value == ":" &&
                        double.TryParse(args[i + 2].Value, out var height)) node.Height = height;
                }
            }
            if (modifier == "lineLimit" && nums.Count > 0) node.LineLimit = (int)nums[0];
        }
    }

    private static string? MapColor(string name) => name switch
    {
        "red" => "#FF3B30", "orange" => "#FF9500", "yellow" => "#FFCC00",
        "green" => "#34C759", "mint" => "#00C7BE", "teal" => "#30B0C7",
        "cyan" => "#32ADE6", "blue" => "#007AFF", "indigo" => "#5856D6",
        "purple" => "#AF52DE", "pink" => "#FF2D55", "brown" => "#A2845E",
        "gray" or "grey" => "#8E8E93", "black" => "#000000", "white" => "#FFFFFF",
        "primary" => "#17191D", "secondary" => "#6B7280", _ => null
    };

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