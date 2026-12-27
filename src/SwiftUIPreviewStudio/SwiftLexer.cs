namespace SwiftUIPreviewStudio;

internal enum TokenKind { Identifier, String, Number, Symbol, End }

internal readonly record struct Token(TokenKind Kind, string Value, int Position);

/// <summary>
/// A tolerant Swift lexical scanner used by the preview parser. It understands
/// Swift identifiers, numeric literals, nested comments, escaped identifiers,
/// and single/multiline string literals. It is not a substitute for Apple's
/// full Swift compiler frontend.
/// </summary>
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

            if (c == '`')
            {
                tokens.Add(ReadEscapedIdentifier());
            }
            else if (IsIdentifierStart(c))
            {
                _position++;
                while (_position < _source.Length && IsIdentifierContinuation(_source[_position]))
                    _position++;
                tokens.Add(new Token(TokenKind.Identifier, _source[start.._position], start));
            }
            else if (c == '"')
            {
                tokens.Add(ReadString());
            }
            else if (char.IsDigit(c))
            {
                tokens.Add(ReadNumber());
            }
            else
            {
                // Keep punctuation as individual tokens because the preview parser
                // uses delimiters such as '.', '(', '{' and '}' for tree structure.
                _position++;
                tokens.Add(new Token(TokenKind.Symbol, c.ToString(), start));
            }
        }

        tokens.Add(new Token(TokenKind.End, string.Empty, _source.Length));
        return tokens;
    }

    private static bool IsIdentifierStart(char c)
        => char.IsLetter(c) || c == '_' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.LetterNumber;

    private static bool IsIdentifierContinuation(char c)
        => char.IsLetterOrDigit(c) || c == '_' ||
           char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark
               or System.Globalization.UnicodeCategory.SpacingCombiningMark
               or System.Globalization.UnicodeCategory.EnclosingMark
               or System.Globalization.UnicodeCategory.LetterNumber;

    private Token ReadEscapedIdentifier()
    {
        int start = _position++;
        var value = new System.Text.StringBuilder();
        while (_position < _source.Length && _source[_position] != '`')
            value.Append(_source[_position++]);
        if (_position < _source.Length) _position++;
        return new Token(TokenKind.Identifier, value.ToString(), start);
    }

    private Token ReadNumber()
    {
        int start = _position++;
        while (_position < _source.Length)
        {
            char c = _source[_position];
            if (char.IsLetterOrDigit(c) || c == '_')
            {
                _position++;
                continue;
            }
            if (c == '.' && Peek(1) != '.' && _position + 1 < _source.Length && char.IsDigit(Peek(1)))
            {
                _position++;
                continue;
            }
            if ((c == '+' || c == '-') && _position > start &&
                (_source[_position - 1] == 'e' || _source[_position - 1] == 'E' ||
                 _source[_position - 1] == 'p' || _source[_position - 1] == 'P'))
            {
                _position++;
                continue;
            }
            break;
        }
        return new Token(TokenKind.Number, _source[start.._position], start);
    }

    private Token ReadString()
    {
        int start = _position;
        bool multiline = Peek(1) == '"' && Peek(2) == '"';
        int delimiterLength = multiline ? 3 : 1;
        _position += delimiterLength;

        var value = new System.Text.StringBuilder();
        while (_position < _source.Length)
        {
            if (MatchesQuoteDelimiter(delimiterLength))
            {
                _position += delimiterLength;
                break;
            }

            char c = _source[_position++];
            if (c == '\\' && _position < _source.Length)
            {
                char escaped = _source[_position++];
                value.Append(escaped switch
                {
                    'n' => '\n',
                    't' => '\t',
                    'r' => '\r',
                    '0' => '\0',
                    '\\' => '\\',
                    '"' => '"',
                    '(' => "\\\\(",
                    _ => escaped
                });
            }
            else
            {
                value.Append(c);
            }
        }

        return new Token(TokenKind.String, value.ToString(), start);
    }

    private bool MatchesQuoteDelimiter(int length)
    {
        if (length == 1) return _source[_position] == '"';
        return _position + 2 < _source.Length &&
               _source[_position] == '"' &&
               _source[_position + 1] == '"' &&
               _source[_position + 2] == '"';
    }

    private char Peek(int offset)
        => _position + offset < _source.Length ? _source[_position + offset] : '\0';

    private void SkipLineComment()
    {
        while (_position < _source.Length && _source[_position] != '\n') _position++;
    }

    private void SkipBlockComment()
    {
        // Swift block comments can nest.
        _position += 2;
        int depth = 1;
        while (_position < _source.Length && depth > 0)
        {
            if (_source[_position] == '/' && Peek(1) == '*')
            {
                depth++;
                _position += 2;
            }
            else if (_source[_position] == '*' && Peek(1) == '/')
            {
                depth--;
                _position += 2;
            }
            else
            {
                _position++;
            }
        }
    }
}
