using System.Globalization;
using System.Text.RegularExpressions;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Restricted state evaluator for interactive preview controls.
/// This is intentionally not a Swift interpreter and never executes arbitrary code.
/// </summary>
internal sealed class PreviewStateStore
{
    private static readonly Regex Interpolation = new(@"\\\((?<name>[\p{L}_][\p{L}\p{N}_]*(?:\.[\p{L}_][\p{L}\p{N}_]*)*)\)", RegexOptions.Compiled);
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, object?> Values => _values;

    public void Set(string name, object? value)
    {
        if (!string.IsNullOrWhiteSpace(name)) _values[name] = value;
    }

    public bool TryGet(string name, out object? value) => _values.TryGetValue(name, out value);

    public bool TryGetCollection(string name, out IReadOnlyList<object?> values)
    {
        if (_values.TryGetValue(name, out var value) && value is IEnumerable<object?> items)
        {
            values = items.ToList();
            return true;
        }
        values = Array.Empty<object?>();
        return false;
    }

    public void Remove(string name) => _values.Remove(name);

    private bool TryResolveExpression(string expression, out object? value)
    {
        value = null;
        var parts = expression.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !_values.TryGetValue(parts[0], out value)) return false;
        for (var i = 1; i < parts.Length; i++)
        {
            if (parts[i] == "count" && value is System.Collections.ICollection collection)
                value = collection.Count;
            else if (value is string textValue && parts[i] is "count" or "length")
                value = textValue.Length;
            else if (value is IReadOnlyDictionary<string, object?> readOnly && readOnly.TryGetValue(parts[i], out var next))
                value = next;
            else if (value is IDictionary<string, object?> dictionary && dictionary.TryGetValue(parts[i], out next))
                value = next;
            else { value = null; return false; }
        }
        return true;
    }

    public string ResolveText(string? template)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;
        if (TryResolveExpression(template.Trim(), out var direct))
            return Convert.ToString(direct, CultureInfo.InvariantCulture) ?? "";
        return Interpolation.Replace(template, match =>
            TryResolveExpression(match.Groups["name"].Value, out var value)
                ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
                : match.Value);
    }

    public bool EvaluateCondition(string? expression)
    {
        var condition = (expression ?? string.Empty).Trim();
        if (condition.Length == 0) return false;
        if (condition.StartsWith("(") && condition.EndsWith(")"))
            return EvaluateCondition(condition[1..^1]);
        var orIndex = condition.IndexOf("||", StringComparison.Ordinal);
        if (orIndex >= 0)
            return EvaluateCondition(condition[..orIndex]) || EvaluateCondition(condition[(orIndex + 2)..]);
        var andIndex = condition.IndexOf("&&", StringComparison.Ordinal);
        if (andIndex >= 0)
            return EvaluateCondition(condition[..andIndex]) && EvaluateCondition(condition[(andIndex + 2)..]);
        if (condition.StartsWith("!")) return !EvaluateCondition(condition[1..]);
        if (condition.EndsWith(".isEmpty", StringComparison.Ordinal))
        {
            var key = condition[..^8];
            if (TryResolveExpression(key, out var collectionValue))
            {
                var isEmpty = collectionValue switch
                {
                    System.Collections.ICollection collection => collection.Count == 0,
                    string text => text.Length == 0,
                    _ => false
                };
                return isEmpty;
            }
        }
        var comparison = Regex.Match(condition, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*(?:\.[\p{L}_][\p{L}\p{N}_]*)*)\s*(?<op>==|!=|>=|<=|>|<)\s*(?<literal>true|false|-?\d+(?:\.\d+)?|""[^""]*"")$");
        if (comparison.Success && TryResolveExpression(comparison.Groups["name"].Value, out var current))
        {
            var literal = comparison.Groups["literal"].Value;
            object? expected = literal switch
            {
                "true" => true,
                "false" => false,
                _ when literal.StartsWith("\"") => literal[1..^1],
                _ when double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
                _ => literal
            };
            var op = comparison.Groups["op"].Value;
            if (current is bool actualBool && expected is bool expectedBool)
                return op == "==" ? actualBool == expectedBool : op == "!=" && actualBool != expectedBool;
            if (double.TryParse(Convert.ToString(current, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var actualNumber) &&
                expected is double expectedNumber)
                return op switch
                {
                    "==" => actualNumber == expectedNumber, "!=" => actualNumber != expectedNumber,
                    ">" => actualNumber > expectedNumber, "<" => actualNumber < expectedNumber,
                    ">=" => actualNumber >= expectedNumber, "<=" => actualNumber <= expectedNumber, _ => false
                };
            var actualText = Convert.ToString(current, CultureInfo.InvariantCulture);
            var expectedText = Convert.ToString(expected, CultureInfo.InvariantCulture);
            return op == "==" ? actualText == expectedText : op == "!=" && actualText != expectedText;
        }
        return _values.TryGetValue(condition, out var value) && value is bool boolean && boolean;
    }

    public bool Execute(IEnumerable<string> statements)
    {
        var changed = false;
        foreach (var raw in statements)
        {
            var statement = raw.Trim().TrimEnd(';');
            if (statement.Length == 0) continue;

            var append = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\.append\(\s*""(?<value>[^""]*)""\s*\)$");
            if (append.Success && _values.TryGetValue(append.Groups["name"].Value, out var collectionValue) &&
                collectionValue is List<object?> collection)
            {
                collection.Add(append.Groups["value"].Value);
                changed = true;
                continue;
            }

            var removeAll = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\.removeAll\(\)$");
            if (removeAll.Success && _values.TryGetValue(removeAll.Groups["name"].Value, out collectionValue) &&
                collectionValue is List<object?> values)
            {
                values.Clear();
                changed = true;
                continue;
            }

            var removeAt = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\.remove\(at:\s*(?<index>\d+)\)$");
            if (removeAt.Success && _values.TryGetValue(removeAt.Groups["name"].Value, out collectionValue) &&
                collectionValue is List<object?> removable &&
                int.TryParse(removeAt.Groups["index"].Value, out var removeIndex) &&
                removeIndex >= 0 && removeIndex < removable.Count)
            {
                removable.RemoveAt(removeIndex);
                changed = true;
                continue;
            }

            var toggle = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\.toggle\(\)$");
            if (toggle.Success && _values.TryGetValue(toggle.Groups["name"].Value, out var current) && current is bool boolean)
            {
                _values[toggle.Groups["name"].Value] = !boolean;
                changed = true;
                continue;
            }

            var arithmetic = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\s*(?<op>\+=|-=)\s*(?<amount>-?\d+(?:\.\d+)?)$");
            if (arithmetic.Success && _values.TryGetValue(arithmetic.Groups["name"].Value, out current) &&
                double.TryParse(Convert.ToString(current, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                double.TryParse(arithmetic.Groups["amount"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            {
                var next = arithmetic.Groups["op"].Value == "+=" ? number + amount : number - amount;
                _values[arithmetic.Groups["name"].Value] = current is int ? (object)(int)next : next;
                changed = true;
                continue;
            }

            var assignment = Regex.Match(statement, @"^(?<name>[\p{L}_][\p{L}\p{N}_]*)\s*=\s*(?<value>true|false|-?\d+(?:\.\d+)?|nil|""(?:\\.|[^""])*"")$");
            if (!assignment.Success) continue;

            var literal = assignment.Groups["value"].Value;
            object? value = literal switch
            {
                "true" => true,
                "false" => false,
                "nil" => null,
                _ when literal.StartsWith("\"") => literal[1..^1],
                _ when int.TryParse(literal, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer) => integer,
                _ when double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out var real) => real,
                _ => literal
            };
            _values[assignment.Groups["name"].Value] = value;
            changed = true;
        }
        return changed;
    }
}
