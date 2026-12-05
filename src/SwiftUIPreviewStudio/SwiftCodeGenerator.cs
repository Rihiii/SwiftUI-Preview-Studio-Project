namespace SwiftUIPreviewStudio;

internal static class SwiftCodeGenerator
{
    public static string Generate(UiNode root)
    {
        var lines = new List<string> { "import SwiftUI", "", "struct ContentView: View {", "    var body: some View {" };
        AppendNode(lines, root, 2);
        lines.Add("    }");
        lines.Add("}");
        lines.Add("");
        return string.Join(Environment.NewLine, lines);
    }

    private static void AppendNode(List<string> lines, UiNode node, int indent)
    {
        string pad = new(' ', indent * 4);
        switch (node.Type)
        {
            case "TabView":
                lines.Add(pad + "TabView {");
                foreach (var child in node.Children)
                {
                    AppendNode(lines, child, indent + 1);
                    string title = Escape(child.TabTitle.Length == 0 ? "タブ" : child.TabTitle);
                    string icon = Escape(child.IconName.Length == 0 ? "circle" : child.IconName);
                    lines.Add(new string(' ', (indent + 1) * 4) + ".tabItem { Label(\"" + title + "\", systemImage: \"" + icon + "\") }");
                }
                lines.Add(pad + "}");
                break;
            case "VStack":
            case "HStack":
                lines.Add(pad + node.Type + " {");
                foreach (var child in node.Children) AppendNode(lines, child, indent + 1);
                lines.Add(pad + "}");
                break;
            case "Text": lines.Add(pad + $"Text(\"{Escape(node.Text)}\")"); break;
            case "Button": lines.Add(pad + $"Button(\"{Escape(node.Text)}\") {{ }}"); break;
            case "Spacer": lines.Add(pad + "Spacer()"); break;
            case "Label": lines.Add(pad + $"Label(\"{Escape(node.Text)}\", systemImage: \"{Escape(node.IconName)}\")"); break;
        }
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
}