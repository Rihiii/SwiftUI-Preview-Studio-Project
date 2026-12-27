using System.IO;
using System.Reflection;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Installs the Swift lexical highlighting definition into AvalonEdit.
/// This is editor-language support; it is deliberately separate from the
/// SwiftUI preview parser and does not pretend to execute Swift code.
/// </summary>
internal static class SwiftLanguageHighlighting
{
    private const string ResourceName = "SwiftUIPreviewStudio.Swift.xshd";

    public static void Apply(TextEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);

        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded Swift highlighting definition was not found: {ResourceName}");

        using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        });

        IHighlightingDefinition definition = HighlightingLoader.Load(reader, HighlightingManager.Instance);
        editor.SyntaxHighlighting = definition;
    }
}
