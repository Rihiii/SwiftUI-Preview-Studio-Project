using TreeSitter;

namespace SwiftUIPreviewStudio;

public sealed record SwiftSyntaxDiagnostic(
    int Line,
    int Column,
    string NodeType,
    string Message);

public sealed record SwiftSourceAnalysisResult(
    bool IsAvailable,
    bool IsValid,
    int SyntaxNodeCount,
    IReadOnlyList<SwiftSyntaxDiagnostic> Diagnostics,
    string? EngineError = null);

/// <summary>
/// Parses complete Swift source files with the Tree-sitter Swift grammar.
/// Unlike the preview translator, this layer accepts the entire Swift file:
/// declarations, expressions, generics, macros, concurrency and SwiftUI DSL
/// are all parsed by the language grammar rather than a hand-maintained View list.
/// This is syntactic parsing, not compiler type-checking or code execution.
/// </summary>
public static class SwiftSourceAnalyzer
{
    private const int MaximumDiagnostics = 20;

    public static SwiftSourceAnalysisResult Analyze(string? source)
    {
        source ??= string.Empty;

        try
        {
            using var language = new Language("swift-tree-sitter-preview.dll", "tree_sitter_swift");
            using var parser = new Parser(language);
            using var tree = parser.Parse(source);

            if (tree is null)
            {
                return new SwiftSourceAnalysisResult(
                    false, false, 0, Array.Empty<SwiftSyntaxDiagnostic>(),
                    "Tree-sitter did not return a syntax tree.");
            }

            var root = tree.RootNode;
            var diagnostics = new List<SwiftSyntaxDiagnostic>();
            var pending = new Stack<Node>();
            pending.Push(root);
            var nodeCount = 0;

            while (pending.Count > 0)
            {
                var node = pending.Pop();
                nodeCount++;

                if ((node.IsError || node.IsMissing) && diagnostics.Count < MaximumDiagnostics)
                {
                    var position = node.StartPosition;
                    var preview = node.Text.Replace("\r", " ").Replace("\n", " ").Trim();
                    if (preview.Length > 80) preview = preview[..80] + "…";

                    var message = node.IsMissing
                        ? $"Missing Swift syntax element ({node.Type})."
                        : $"Unexpected or invalid Swift syntax ({node.Type}).";

                    if (!string.IsNullOrWhiteSpace(preview))
                        message += $" Near: {preview}";

                    diagnostics.Add(new SwiftSyntaxDiagnostic(
                        position.Row + 1,
                        position.Column + 1,
                        node.Type,
                        message));
                }

                // Traverse every child, including anonymous punctuation nodes,
                // so missing delimiters and parser recovery nodes are included.
                for (var i = node.Children.Count - 1; i >= 0; i--)
                    pending.Push(node.Children[i]);
            }

            return new SwiftSourceAnalysisResult(
                true,
                !root.HasError,
                nodeCount,
                diagnostics);
        }
        catch (Exception ex) when (
            ex is DllNotFoundException or
            EntryPointNotFoundException or
            BadImageFormatException or
            InvalidOperationException or
            TypeInitializationException)
        {
            return new SwiftSourceAnalysisResult(
                false,
                false,
                0,
                Array.Empty<SwiftSyntaxDiagnostic>(),
                ex.Message);
        }
    }
}
