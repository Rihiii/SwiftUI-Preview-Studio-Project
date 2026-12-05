namespace SwiftUIPreviewStudio;

internal sealed class SwiftParser
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
        { "TabView", "VStack", "HStack", "Text", "Button", "Spacer", "Label" };
    private readonly List<Token> _tokens;
    private int _index;

    public SwiftParser(string source) => _tokens = new SwiftLexer(source).Tokenize();

    public UiNode Parse()
    {
        while (Current.Kind != TokenKind.End && !(Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value)))
            _index++;
        if (Current.Kind == TokenKind.End) throw Error("TabView、VStack、HStack、Text、Button、Spacer のいずれかが見つかりません。");
        var root = ParseView();
        if (root.Type != "TabView")
        {
            var wrapper = new UiNode { Type = "VStack" };
            wrapper.Children.Add(root);
            return wrapper;
        }
        if (root.Children.Count == 0) throw Error("TabView の中に表示できる画面がありません。");
        return root;
    }

    private UiNode ParseView()
    {
        var type = Expect(TokenKind.Identifier).Value;
        if (!Supported.Contains(type)) throw Error($"未対応のビューです: {type}");
        var node = new UiNode { Type = type };

        if (Match("("))
        {
            var firstString = Current.Kind == TokenKind.String ? Advance().Value : string.Empty;
            node.Text = firstString;
            while (!AtEnd && !Match(")"))
            {
                if (Match(",")) continue;
                Advance();
            }
        }

        if (Match("{"))
        {
            if (type is "VStack" or "HStack" or "TabView")
                ParseChildrenInto(node);
            else
                SkipBalancedBlock();
        }

        ParseModifiers(node);
        return node;
    }

    private void ParseChildrenInto(UiNode parent)
    {
        while (!AtEnd && !Is("}"))
        {
            if (Current.Kind == TokenKind.Identifier && Supported.Contains(Current.Value))
                parent.Children.Add(ParseView());
            else
                Advance();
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
                node.IconName = label.IconName;
            }
            else if (Match("("))
            {
                int depth = 1;
                while (!AtEnd && depth > 0)
                {
                    if (Match("(")) depth++;
                    else if (Match(")")) depth--;
                    else Advance();
                }
            }
        }
    }

    private UiNode FindLabelInBlock()
    {
        UiNode label = new() { Type = "Label", Text = "タブ", IconName = "circle" };
        while (!AtEnd && !Is("}"))
        {
            if (Is("Label"))
            {
                Advance();
                if (Match("("))
                {
                    if (Current.Kind == TokenKind.String) label.Text = Advance().Value;
                    while (!AtEnd && !Match(")"))
                    {
                        if (Current.Kind == TokenKind.Identifier && Current.Value == "systemImage")
                        {
                            Advance(); Match(":");
                            if (Current.Kind == TokenKind.String) label.IconName = Advance().Value;
                        }
                        else Advance();
                    }
                }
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

    private Token Current => _tokens[Math.Min(_index, _tokens.Count - 1)];
    private bool AtEnd => Current.Kind == TokenKind.End;
    private Token Advance() { var token = Current; if (!AtEnd) _index++; return token; }
    private bool Is(string value) => Current.Value == value;
    private bool Match(string value) { if (!Is(value)) return false; Advance(); return true; }
    private Token Expect(TokenKind kind)
    {
        if (Current.Kind != kind) throw Error($"'{Current.Value}' の位置に構文エラーがあります。");
        return Advance();
    }
    private void Expect(string value)
    {
        if (!Match(value)) throw Error($"'{value}' が必要です（現在: '{Current.Value}'）。");
    }
    private Exception Error(string message) => new FormatException($"{message} (位置: {Current.Position})");
}