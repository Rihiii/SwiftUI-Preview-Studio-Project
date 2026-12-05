namespace SwiftUIPreviewStudio;

internal enum TokenKind { Identifier, String, Number, Symbol, End }

internal readonly record struct Token(TokenKind Kind, string Value, int Position);

internal sealed class SwiftLexer
{
    private readonly string _source;
    private int _position;

    public SwiftLexer(string source) => _source = source ?? string.Empty;

    public List<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (_position < _source.Length)
        {
            char c = _source[_position];
            if (char.IsWhiteSpace(c)) { _position++; continue; }
            if (c == '/' && Peek(1) == '/') { SkipLineComment(); continue; }
            if (c == '/' && Peek(1) == '*') { SkipBlockComment(); continue; }

            int start = _position;
            if (char.IsLetter(c) || c == '_')
            {
                _position++;
                while (_position < _source.Length && (char.IsLetterOrDigit(_source[_position]) || _source[_position] == '_')) _position++;
                tokens.Add(new Token(TokenKind.Identifier, _source[start.._position], start));
            }
            else if (c == '"')
            {
                tokens.Add(ReadString());
            }
            else if (char.IsDigit(c))
            {
                _position++;
                while (_position < _source.Length && (char.IsDigit(_source[_position]) || _source[_position] == '.')) _position++;
                tokens.Add(new Token(TokenKind.Number, _source[start.._position], start));
            }
            else
            {
                _position++;
                tokens.Add(new Token(TokenKind.Symbol, c.ToString(), start));
            }
        }
        tokens.Add(new Token(TokenKind.End, string.Empty, _source.Length));
        return tokens;
    }

    private char Peek(int offset) => _position + offset < _source.Length ? _source[_position + offset] : '\0';

    private void SkipLineComment()
    {
        while (_position < _source.Length && _source[_position] != '\n') _position++;
    }

    private void SkipBlockComment()
    {
        _position += 2;
        while (_position < _source.Length - 1 && !(_source[_position] == '*' && _source[_position + 1] == '/')) _position++;
        _position = Math.Min(_source.Length, _position + 2);
    }

    private Token ReadString()
    {
        int start = _position++;
        var value = new System.Text.StringBuilder();
        while (_position < _source.Length)
        {
            char c = _source[_position++];
            if (c == '"') break;
            if (c == '\\' && _position < _source.Length)
            {
                char escaped = _source[_position++];
                value.Append(escaped switch { 'n' => '\n', 't' => '\t', 'r' => '\r', _ => escaped });
            }
            else value.Append(c);
        }
        return new Token(TokenKind.String, value.ToString(), start);
    }
}