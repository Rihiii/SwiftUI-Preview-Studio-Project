using SwiftUIPreviewStudio;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
    Console.WriteLine("PASS: " + message);
}

var sample = """
TabView {
    VStack {
        Text("ホーム")
        HStack {
            Text("左")
            Text("右")
        }
        Button("実行") {
            // action
        }
        Spacer()
    }
    .tabItem {
        Label("Home", systemImage: "house")
    }
    VStack {
        Text("設定")
    }
    .tabItem {
        Label("Settings", systemImage: "gear")
    }
}
""";

var root = new SwiftParser(sample).Parse();
Check(root.IsTabView, "TabView root parsed");
Check(root.Children.Count == 2, "two tabs parsed");
Check(root.Children[0].TabTitle == "Home", "first tab title parsed");
Check(root.Children[0].IconName == "house", "first tab icon parsed");
Check(root.Children[0].Children.Count == 4, "nested view children parsed");
Check(root.Children[0].Children[1].Type == "HStack", "HStack parsed");
Check(root.Children[0].Children[1].Children.Count == 2, "nested HStack children parsed");
Check(root.Children[0].Children[2].Type == "Button", "Button parsed and closure skipped");
Check(root.Children[1].TabTitle == "Settings", "second tab title parsed");

var swift = SwiftCodeGenerator.Generate(root);
Check(swift.Contains("import SwiftUI"), "Swift source header generated");
Check(swift.Contains("Text(\"ホーム\")"), "Text translated to Swift");
Check(swift.Contains(".tabItem { Label(\"Home\", systemImage: \"house\") }"), "tabItem translated to Swift");
Check(swift.Contains("Button(\"実行\") { }"), "Button translated to Swift");

bool malformedRejected = false;
try { _ = new SwiftParser("TabView { VStack { Text(\"broken\") }").Parse(); }
catch (FormatException) { malformedRejected = true; }
Check(malformedRejected, "missing closing brace rejected safely");

bool emptyRejected = false;
try { _ = new SwiftParser(string.Empty).Parse(); }
catch (FormatException) { emptyRejected = true; }
Check(emptyRejected, "empty source rejected safely");

Console.WriteLine("All parser/generator smoke tests passed.");
