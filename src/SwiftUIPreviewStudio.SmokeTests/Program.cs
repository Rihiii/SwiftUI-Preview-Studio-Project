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


var glassSample = """
ZStack {
    VStack {
        Image(systemName: "sparkles")
        Text("Liquid Glass")
    }
    .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 22))
}
""";
var glassRoot = new SwiftParser(glassSample).Parse();
var glassStack = glassRoot.Children[0].Children[0];
Check(glassStack.Type == "VStack", "ZStack and VStack parsed");
Check(glassStack.IsGlass, "ultraThinMaterial modifier detected");
Check(glassStack.Children[0].Type == "Image", "SF Symbols Image parsed");
Check(glassStack.Children[0].SystemImage == "sparkles", "Image systemName parsed");

var controlsSample = """
NavigationStack {
    List {
        Section {
            Toggle("通知", isOn: .constant(true))
            TextField("名前", text: .constant(""))
            Slider(value: .constant(0.5))
            ProgressView()
        }
    }
}
""";
var controlsRoot = new SwiftParser(controlsSample).Parse();
var navigation = controlsRoot.Children[0];
Check(navigation.Type == "NavigationStack", "NavigationStack parsed");
Check(navigation.Children[0].Type == "List", "List parsed");
Check(navigation.Children[0].Children[0].Children.Count == 4, "common form controls parsed");


var glassSwift = SwiftCodeGenerator.Generate(glassRoot);
Check(glassSwift.Contains(".background(.ultraThinMaterial"), "glass material modifier exported");

var gradientSample = """
ZStack {
    LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)
    Text("Title").font(.system(size: 42))
}
""";
var gradientRoot = new SwiftParser(gradientSample).Parse();
Check(gradientRoot.Children[0].Children[0].Type == "LinearGradient", "LinearGradient parsed");
Check(gradientRoot.Children[0].Children[1].FontSize == 42, "system font size modifier parsed");
Check(SwiftCodeGenerator.Generate(gradientRoot).Contains("LinearGradient(colors:"), "gradient exported to Swift");


var advancedBuilderSample = """"
VStack {
    if isSignedIn {
        Text("Welcome")
    } else {
        Text("Sign in")
    }
    ForEach(items) { item in
        HStack {
            Image(systemName: "star.fill")
            Text(item.title)
        }
    }
    Text("""
        Multiline
        Swift string
        """)
}
"""";
var advancedBuilderRoot = new SwiftParser(advancedBuilderSample).Parse();
var advancedStack = advancedBuilderRoot.Children[0];
Check(advancedStack.Type == "VStack", "advanced ViewBuilder root parsed");
Check(advancedStack.Children.Count == 4, "nested if/else and ForEach content preserved");
Check(advancedStack.Children[0].Text == "Welcome", "if branch view parsed");
Check(advancedStack.Children[1].Text == "Sign in", "else branch view parsed");
Check(advancedStack.Children[2].Type == "ForEach", "ForEach container parsed");
Check(advancedStack.Children[2].Children[0].Type == "HStack", "ForEach item view parsed");
Check(advancedStack.Children[3].Text.Contains("Multiline"), "multiline Swift string parsed");

var extendedComponentsSample = """
NavigationStack {
    GeometryReader { proxy in
        ScrollView {
            LazyVGrid(columns: columns) {
                ForEach(items) { item in
                    ContentUnavailableView("No Items", systemImage: "tray")
                }
            }
        }
    }
}
""";
var extendedComponentsRoot = new SwiftParser(extendedComponentsSample).Parse();
Check(extendedComponentsRoot.Children[0].Type == "NavigationStack", "NavigationStack root parsed");
Check(extendedComponentsRoot.Children[0].Children[0].Type == "GeometryReader", "GeometryReader parsed");
Check(extendedComponentsRoot.Children[0].Children[0].Children[0].Type == "ScrollView", "ScrollView parsed");

Check(SwiftLanguageHighlighting.LoadDefinition().Name == "Swift", "Swift Xcode-style syntax definition loads");

Console.WriteLine("All parser/generator smoke tests passed.");
