using System.IO;
using System.Reflection;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Loads the Swift lexical highlighting definition for AvalonEdit.
/// The definition follows the Xcode Default (Dark) color categories.
/// </summary>
public static class SwiftLanguageHighlighting
{
    private const string ResourceName = "SwiftUIPreviewStudio.Swift.xshd";

    public static IHighlightingDefinition LoadDefinition()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded Swift highlighting definition was not found: {ResourceName}");

        using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        });

        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    public static void Apply(TextEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        editor.SyntaxHighlighting = LoadDefinition();
    }
}
