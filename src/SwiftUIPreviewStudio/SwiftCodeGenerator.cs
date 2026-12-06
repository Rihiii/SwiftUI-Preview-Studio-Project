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
                    lines.Add(new string(' ', (indent + 1) * 4) + $".tabItem {{ Label(\"{title}\", systemImage: \"{icon}\") }}");
                }
                lines.Add(pad + "}");
                break;
            case "VStack": case "HStack": case "ZStack":
            case "ScrollView": case "NavigationStack": case "NavigationSplitView":
            case "List": case "Form": case "Section": case "Group":
            case "LazyVStack": case "LazyHStack":
                lines.Add(pad + node.Type + " {");
                foreach (var child in node.Children) AppendNode(lines, child, indent + 1);
                lines.Add(pad + "}");
                break;
            case "Text":
                lines.Add(pad + $"Text(\"{Escape(node.Text)}\")");
                if (node.FontSize is not null) lines.Add(pad + $".font(.system(size: {node.FontSize.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}))");
                break;
            case "Button": lines.Add(pad + $"Button(\"{Escape(node.Text)}\") {{ }}"); break;
            case "Image": lines.Add(pad + $"Image(systemName: \"{Escape(node.SystemImage)}\")"); break;
            case "Label": lines.Add(pad + $"Label(\"{Escape(node.Text)}\", systemImage: \"{Escape(node.SystemImage)}\")"); break;
            case "Spacer": lines.Add(pad + "Spacer()"); break;
            case "Divider": lines.Add(pad + "Divider()"); break;
            case "RoundedRectangle": lines.Add(pad + $"RoundedRectangle(cornerRadius: {node.CornerRadius ?? 12})"); break;
            case "Rectangle": lines.Add(pad + "Rectangle()"); break;
            case "Circle": lines.Add(pad + "Circle()"); break;
            case "Capsule": lines.Add(pad + "Capsule()"); break;
            case "Toggle": lines.Add(pad + $"Toggle(\"{Escape(node.Text)}\", isOn: .constant(true))"); break;
            case "TextField": lines.Add(pad + $"TextField(\"{Escape(node.Text)}\", text: .constant(\"\"))"); break;
            case "SecureField": lines.Add(pad + $"SecureField(\"{Escape(node.Text)}\", text: .constant(\"\"))"); break;
            case "Slider": lines.Add(pad + "Slider(value: .constant(0.5))"); break;
            case "ProgressView": lines.Add(pad + "ProgressView()"); break;
            case "Picker": lines.Add(pad + $"Picker(\"{Escape(node.Text)}\", selection: .constant(0)) {{ }}"); break;
            case "Color": lines.Add(pad + "Color.blue"); break;
            case "LinearGradient": lines.Add(pad + "LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)"); break;
            case "RadialGradient": lines.Add(pad + "RadialGradient(colors: [.blue, .black], center: .center, startRadius: 0, endRadius: 300)"); break;
            case "AngularGradient": lines.Add(pad + "AngularGradient(colors: [.blue, .purple], center: .center)"); break;
            case "AsyncImage": lines.Add(pad + $"AsyncImage(url: URL(string: \"{Escape(node.Text)}\"))"); break;
            case "DatePicker": lines.Add(pad + $"DatePicker(\"{Escape(node.Text)}\", selection: .constant(Date()))"); break;
            case "Stepper": lines.Add(pad + $"Stepper(\"{Escape(node.Text)}\", value: .constant(0))"); break;
            case "TextEditor": lines.Add(pad + "TextEditor(text: .constant(\"\"))"); break;
            case "NavigationLink": lines.Add(pad + $"NavigationLink(\"{Escape(node.Text)}\", destination: EmptyView())"); break;
            case "Menu": lines.Add(pad + $"Menu(\"{Escape(node.Text)}\") {{ }}"); break;
        }

        if (node.IsGlass)
            lines.Add(pad + $".background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: {node.CornerRadius ?? 22}))");
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
}