using SwiftUIPreviewStudio;
using System.IO.Compression;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
    Console.WriteLine("PASS: " + message);
}

// Each simulated device gets isolated preferences. The dedicated persistence
// test below intentionally shares one explicit path across runtime restarts.
static PreviewOSRuntime CreateIsolatedPreviewOSRuntime() =>
    new(PreviewOSDeviceProfile.IPhone17Pro, Path.Combine(
        Path.GetTempPath(), "PreviewOS-Smoke-" + Guid.NewGuid().ToString("N"), "settings.json"));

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
Check(advancedStack.Children.Count == 3, "if/else is grouped and ForEach content is preserved");
Check(advancedStack.Children[0].Type == "Conditional", "if/else is represented by a conditional node");
Check(advancedStack.Children[0].Children[0].Children[0].Text == "Welcome", "if true-branch view parsed");
Check(advancedStack.Children[0].Children[1].Children[0].Text == "Sign in", "if else-branch view parsed");
Check(advancedStack.Children[1].Type == "ForEach", "ForEach container parsed");
Check(advancedStack.Children[1].Children[0].Type == "HStack", "ForEach item view parsed");
Check(advancedStack.Children[2].Text.Contains("Multiline"), "multiline Swift string parsed");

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


var fullSwiftLanguageSample = """
import Foundation
import SwiftUI

@propertyWrapper
struct Clamped<Value: Comparable> {
    private var value: Value
    private let range: ClosedRange<Value>

    init(wrappedValue: Value, _ range: ClosedRange<Value>) {
        self.range = range
        self.value = min(max(wrappedValue, range.lowerBound), range.upperBound)
    }

    var wrappedValue: Value {
        get { value }
        set { value = min(max(newValue, range.lowerBound), range.upperBound) }
    }
}

protocol Reloadable {
    associatedtype Item
    func reload() async throws -> [Item]
}

enum LoadState<Value> {
    case idle
    case loading
    case loaded(Value)
    case failed(any Error)
}

actor ItemStore {
    private var values: [String] = []

    func append(_ value: String) async {
        values.append(value)
    }

    func snapshot() -> [String] {
        values
    }
}

@MainActor
struct FullLanguageSample: View {
    @State private var title = "Swift"
    @State private var state: LoadState<[String]> = .idle
    @Clamped(0...100) private var progress = 40

    var body: some View {
        NavigationStack {
            List {
                if case .loaded(let values) = state {
                    ForEach(values, id: \.self) { value in
                        Text(value)
                    }
                } else {
                    Text(title)
                }

                switch state {
                case .idle:
                    Text("Idle")
                case .loading:
                    ProgressView()
                case .loaded(let values) where !values.isEmpty:
                    Text("Loaded: \(values.count)")
                case .loaded:
                    ContentUnavailableView("Empty", systemImage: "tray")
                case .failed(let error):
                    Text(error.localizedDescription)
                }
            }
            .task {
                if #available(iOS 17, *) {
                    title = "Modern Swift"
                }
            }
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button("Reload") { Task { await reload() } }
                }
            }
        }
    }

    private func reload() async {
        state = .loading
        let store = ItemStore()
        await store.append("One")
        state = .loaded(await store.snapshot())
    }
}

extension Array where Element: Identifiable {
    var identifiedItems: [Element] { self }
}

#Preview {
    FullLanguageSample()
}
""";
var completeSwiftAnalysis = SwiftSourceAnalyzer.Analyze(fullSwiftLanguageSample);
Check(completeSwiftAnalysis.IsAvailable, "Tree-sitter Swift native grammar loads: " + (completeSwiftAnalysis.EngineError ?? "unknown error"));
Check(completeSwiftAnalysis.IsValid, "full Swift source parses (property wrappers, protocols, generics, enums, actors, async, SwiftUI and macros): " + string.Join(" | ", completeSwiftAnalysis.Diagnostics.Select(d => $"{d.Line}:{d.Column} {d.Message}")));
Check(completeSwiftAnalysis.SyntaxNodeCount > 100, "complete Swift syntax tree is produced");

var malformedSwiftAnalysis = SwiftSourceAnalyzer.Analyze("""
struct BrokenView: View {
    var body: some View {
        VStack {
            Text("missing closing braces")
        }
}
""");
Check(malformedSwiftAnalysis.IsAvailable, "Swift parser remains available after a malformed file");
Check(!malformedSwiftAnalysis.IsValid, "whole-file Swift parser reports missing closing braces");
Check(malformedSwiftAnalysis.Diagnostics.Count > 0, "Swift syntax diagnostics include source positions");

var plainSwiftFile = SwiftSourceAnalyzer.Analyze("""
import Foundation

struct Person {
    let name: String
    let age: Int
}

func greet(_ person: Person) async -> String {
    "Hello, \(person.name)"
}
""");
Check(plainSwiftFile.IsAvailable && plainSwiftFile.IsValid, "non-SwiftUI Swift source also parses");


var realisticFileSample = """
import SwiftUI

struct HelperView: View {
    var body: some View {
        Text("Helper should not be selected")
    }
}

struct ContentView: View {
    var body: some View {
        VStack(spacing: 18) {
            Text("Welcome")
                .font(.title)
                .foregroundStyle(.indigo)
                .padding(12)
            HStack {
                Image(systemName: "star.fill")
                Text("Favorites")
            }
            .background(.thinMaterial)
            Button("Continue") { }
                .background(.blue)
        }
    }
}
""";
var realisticRoot = new SwiftParser(realisticFileSample).Parse();
var realisticStack = realisticRoot.Children[0];
Check(realisticStack.Type == "VStack", "primary ContentView body selected instead of helper View");
Check(realisticStack.Spacing == 18, "VStack spacing parsed");
Check(realisticStack.Children[0].FontSize == 28, "SwiftUI title font mapped to preview size");
Check(realisticStack.Children[0].ForegroundColor == "#5856D6", "foregroundStyle color mapped");
Check(realisticStack.Children[0].Padding == 12, "padding amount parsed");
Check(realisticStack.Children[1].Type == "HStack", "nested HStack in complete Swift file parsed");
Check(realisticStack.Children[2].BackgroundColor == "#007AFF", "button background color parsed");

Console.WriteLine("All parser/generator smoke tests passed.");


// Restricted interactive preview-state runtime checks.
var previewState = new PreviewStateStore();
previewState.Set("count", 2);
previewState.Set("enabled", false);
Check(previewState.ResolveText("""Count: \(count)""") == "Count: 2", "state interpolation resolves values");
Check(previewState.Execute(new[] { "count += 1", "enabled.toggle()" }), "supported state actions execute");
Check(previewState.ResolveText("""Count: \(count)""") == "Count: 3", "integer state increments");
Check(previewState.TryGet("enabled", out var enabledValue) && enabledValue is true, "boolean state toggles");
Check(previewState.Execute(new[] { "count = 9" }) && previewState.ResolveText("\\(count)") == "9", "state assignment updates values");


var statefulSwiftSample = """
import SwiftUI
struct ContentView: View {
    @State private var count = 0
    @State private var enabled = false
    var body: some View {
        VStack {
            Text("Count: \(count)")
            Toggle("Enabled", isOn: $enabled)
            TextField("Name", text: $name)
            Button("Add") {
                count += 1
                enabled.toggle()
            }
        }
    }
}
""";
var statefulRoot = new SwiftParser(statefulSwiftSample).Parse();
var statefulStack = statefulRoot.Children[0];
Check(statefulStack.StateStore?.ResolveText("""Count: \(count)""") == "Count: 0", "@State defaults are loaded into preview runtime");
Check(statefulStack.Children[1].BindingKey == "enabled", "Toggle binding key is parsed");
Check(statefulStack.Children[2].BindingKey == "name", "TextField binding key is parsed");
Check(statefulStack.Children[3].ActionStatements.Count == 2, "Button action statements are captured; count=" + statefulStack.Children[3].ActionStatements.Count + "; values=" + string.Join(" || ", statefulStack.Children[3].ActionStatements));
Check(statefulStack.StateStore?.Execute(statefulStack.Children[3].ActionStatements) == true, "Button action mutates preview state");
Check(statefulStack.StateStore?.ResolveText("""Count: \(count)""") == "Count: 1", "button action updates interpolated state text");
Check(statefulStack.StateStore?.TryGet("enabled", out var statefulEnabled) == true && statefulEnabled is true, "button action toggles bound state");


var conditionalSwiftSample = """
import SwiftUI
struct ContentView: View {
    @State private var enabled = true
    var body: some View {
        VStack {
            if enabled {
                Text("Enabled")
            } else {
                Text("Disabled")
            }
        }
    }
}
""";
var conditionalRoot = new SwiftParser(conditionalSwiftSample).Parse();
var conditionalNode = conditionalRoot.Children[0].Children[0];
Check(conditionalNode.Type == "Conditional", "if/else is preserved as a conditional preview node");
Check(conditionalNode.StateStore?.EvaluateCondition(conditionalNode.ConditionExpression) == true, "boolean conditional evaluates true branch");
Check(conditionalNode.StateStore?.Execute(new[] { "enabled.toggle()" }) == true, "conditional state can be changed by preview action");
Check(conditionalNode.StateStore?.EvaluateCondition(conditionalNode.ConditionExpression) == false, "boolean conditional evaluates false branch after state change");


var foreachSwiftSample = """
import SwiftUI
struct ContentView: View {
    @State private var entries = ["Alpha", "Beta", "Gamma"]
    var body: some View {
        VStack {
            ForEach(entries, id: \.self) { entry in
                Text(entry)
            }
        }
    }
}
""";
var foreachRoot = new SwiftParser(foreachSwiftSample).Parse();
var foreachNode = foreachRoot.Children[0].Children[0];
Check(foreachNode.Type == "ForEach", "ForEach closure becomes an iterable node");
Check(foreachNode.CollectionKey == "entries", "ForEach collection identifier is parsed");
Check(foreachNode.ItemVariable == "entry", "ForEach item variable is parsed");
Check(foreachNode.Children[0].Text == "entry", "ForEach dynamic Text expression is parsed");
IReadOnlyList<object?> foreachValues = foreachNode.StateStore is not null && foreachNode.StateStore.TryGetCollection("entries", out var loadedForeachValues) ? loadedForeachValues : Array.Empty<object?>();
Check(foreachValues.Count == 3, "@State array literal becomes preview collection");
foreachNode.StateStore?.Set(foreachNode.ItemVariable, foreachValues[1]);
Check(foreachNode.StateStore?.ResolveText("entry") == "Beta", "ForEach item value resolves in preview scope");


var customViewSample = """
import SwiftUI
struct BadgeView: View {
    var body: some View {
        HStack {
            Text("Custom badge")
            Image(systemName: "star.fill")
        }
    }
}
struct ContentView: View {
    var body: some View {
        VStack {
            BadgeView()
            Text("Main content")
        }
    }
}
""";
var customViewRoot = new SwiftParser(customViewSample).Parse();
var customBody = customViewRoot.Children[0];
var customViewNode = customBody.Children[0];
Check(customViewNode.Type == "CustomView", "referenced custom View creates an isolated instance");
Check(customViewNode.Children[0].Type == "HStack", "referenced custom View expands to its body");
Check(customViewNode.Children[0].Children[0].Text == "Custom badge", "custom View body content is preserved");

var navigationSample = """
import SwiftUI
struct DetailView: View {
    var body: some View {
        VStack { Text("Detail screen") }
    }
}
struct ContentView: View {
    var body: some View {
        NavigationStack {
            VStack {
                Text("Home screen")
                NavigationLink("Open details") {
                    DetailView()
                }
            }
        }
    }
}
""";
var navigationRoot = new SwiftParser(navigationSample).Parse();
var navigationStackNode = navigationRoot.Children[0];
var navigationContent = navigationStackNode.Children[0];
var navigationLinkNode = navigationContent.Children[1];
Check(navigationStackNode.Type == "NavigationStack", "NavigationStack node is preserved");
Check(navigationLinkNode.Type == "NavigationLink", "NavigationLink node is parsed");
Check(navigationLinkNode.Children.Count == 1 &&
    navigationLinkNode.Children[0].Type == "CustomView" &&
    navigationLinkNode.Children[0].Children[0].Children[0].Text == "Detail screen",
    "NavigationLink destination expands custom View with its isolated instance wrapper");
Check(navigationLinkNode.NavigationContext is not null && ReferenceEquals(navigationLinkNode.NavigationContext, navigationStackNode.NavigationContext), "navigation destination shares its navigation context");
navigationLinkNode.NavigationContext?.Navigate(navigationLinkNode.Children[0]);
Check(navigationStackNode.NavigationContext?.Current is not null, "navigation context pushes destination");
navigationStackNode.NavigationContext?.GoBack();
Check(navigationStackNode.NavigationContext?.Current is null, "navigation context returns to root");


var styledSample = """
VStack(spacing: 12) {
    Text("Animated heading")
        .font(.title)
        .bold()
        .italic()
        .multilineTextAlignment(.center)
        .padding()
        .animation(.easeInOut(duration: 0.3), value: title)
}
""";
var styledRoot = new SwiftParser(styledSample).Parse();
var styledText = styledRoot.Children[0].Children[0];
Check(styledText.IsBold && styledText.IsItalic, "bold and italic text modifiers are parsed");
Check(styledText.TextAlignment == "center", "multiline text alignment is parsed");
Check(styledText.Padding == 16, "empty padding modifier uses SwiftUI default spacing");
Check(styledText.AnimationDurationMs == 300, "animation duration is parsed in milliseconds");

Check(foreachNode.StateStore?.Execute(new[] { "entries.append(\"Delta\")" }) == true, "ForEach preview state supports appending items");
Check(foreachNode.StateStore is not null && foreachNode.StateStore.TryGetCollection("entries", out var appendedValues) && appendedValues.Count == 4, "appended collection item becomes available to ForEach");
Check(foreachNode.StateStore?.Execute(new[] { "entries.remove(at: 1)" }) == true, "ForEach preview state supports removing an item by index");
Check(foreachNode.StateStore is not null && foreachNode.StateStore.TryGetCollection("entries", out var reducedValues) && reducedValues.Count == 3, "removed collection item no longer appears in ForEach");

previewState.Set("items", new List<object?> { "One" });
Check(previewState.EvaluateCondition("count >= 2 && enabled == true"), "state conditions support comparison and logical AND");
Check(previewState.EvaluateCondition("count == 2 || enabled"), "state conditions support logical OR");
previewState.Set("disabled", false);
Check(previewState.EvaluateCondition("!disabled"), "state conditions support logical NOT");
Check(previewState.EvaluateCondition("items.count == 1"), "state conditions can read collection count");
Check(!previewState.EvaluateCondition("items.isEmpty"), "state conditions can evaluate collection isEmpty");


var parameterizedViewSample = """
import SwiftUI
struct GreetingView: View {
    let name: String
    let age: Int
    var body: some View {
        VStack {
            Text("Hello, \(name)")
            Text("Age: \(age)")
        }
    }
}
struct ContentView: View {
    var body: some View {
        VStack {
            GreetingView(name: "Ada", age: 28)
        }
    }
}
""";
var parameterizedRoot = new SwiftParser(parameterizedViewSample).Parse();
var parameterizedNode = parameterizedRoot.Children[0].Children[0];
Check(parameterizedNode.Type == "CustomView", "parameterized custom View is wrapped with local state");
Check(parameterizedNode.LocalState["name"]?.ToString() == "Ada", "custom View string argument is captured");
Check(parameterizedNode.LocalState["age"] is int parameterizedAge && parameterizedAge == 28, "custom View numeric argument is captured");
object? previousName = null;
var previousNameExists = parameterizedNode.StateStore is not null &&
    parameterizedNode.StateStore.TryGet("name", out previousName);
parameterizedNode.StateStore?.Set("name", parameterizedNode.LocalState["name"]);
Check(parameterizedNode.StateStore?.ResolveText("""Hello, \(name)""") == "Hello, Ada", "custom View arguments resolve in local preview scope");
if (previousNameExists) parameterizedNode.StateStore?.Set("name", previousName);
else parameterizedNode.StateStore?.Remove("name");


var rangeForEachSample = """
VStack {
    ForEach(0..<4, id: \.self) { index in
        Text(index)
    }
}
""";
var rangeForEachRoot = new SwiftParser(rangeForEachSample).Parse();
var rangeForEachNode = rangeForEachRoot.Children[0].Children[0];
Check(rangeForEachNode.RangeStart == 0 && rangeForEachNode.RangeEndExclusive == 4, "ForEach half-open integer range is parsed");
Check(rangeForEachNode.ItemVariable == "index", "range ForEach item identifier is parsed");
var rangeItems = Enumerable.Range(rangeForEachNode.RangeStart!.Value,
    rangeForEachNode.RangeEndExclusive!.Value - rangeForEachNode.RangeStart!.Value);
Check(rangeItems.SequenceEqual(new[] { 0, 1, 2, 3 }), "ForEach half-open range expands into its values");

var conditionalModifierSample = """
VStack {
    if enabled {
        Text("Visible")
    } else {
        Text("Hidden")
    }
    .transition(.opacity)
    .animation(.easeInOut(duration: 0.25), value: enabled)
}
""";
var conditionalModifierRoot = new SwiftParser(conditionalModifierSample).Parse();
var conditionalModifierNode = conditionalModifierRoot.Children[0].Children[0];
Check(conditionalModifierNode.Type == "Conditional", "conditional modifier chain remains attached to its branch");
Check(conditionalModifierNode.AnimationDurationMs == 250, "conditional animation duration is parsed");

Check(previewState.Execute(new[] { "displayName = \"Ada\"" }), "preview state supports assigning string values");
Check(previewState.ResolveText("displayName") == "Ada", "assigned string state value resolves in preview");


// Archive integration test: preserve original project sources and asset catalog.
var exportTestRoot = Path.Combine(Path.GetTempPath(), "SwiftUIPreviewStudioExportTest-" + Guid.NewGuid().ToString("N"));
var exportViewPath = Path.Combine(exportTestRoot, "Views", "ContentView.swift");
var exportHelperPath = Path.Combine(exportTestRoot, "Models", "Person.swift");
var exportAppPath = Path.Combine(exportTestRoot, "App", "MyApp.swift");
var exportAssetPath = Path.Combine(exportTestRoot, "Assets.xcassets", "Accent.colorset", "Contents.json");
var exportZipPath = Path.Combine(Path.GetTempPath(), "SwiftUIPreviewStudioExportTest-" + Guid.NewGuid().ToString("N") + ".zip");
var iconExportZipPath = Path.Combine(Path.GetTempPath(), "SwiftUIPreviewStudioExportIconTest-" + Guid.NewGuid().ToString("N") + ".zip");
try
{
    Directory.CreateDirectory(Path.GetDirectoryName(exportViewPath)!);
    Directory.CreateDirectory(Path.GetDirectoryName(exportHelperPath)!);
    Directory.CreateDirectory(Path.GetDirectoryName(exportAppPath)!);
    Directory.CreateDirectory(Path.GetDirectoryName(exportAssetPath)!);
    File.WriteAllText(exportViewPath, "import SwiftUI\nstruct ContentView: View { var body: some View { Text(\"Old\") } }");
    File.WriteAllText(exportHelperPath, "struct Person { let name: String }");
    File.WriteAllText(exportAppPath, "import SwiftUI\n@main struct MyApp: App { var body: some Scene { WindowGroup { ContentView() } } }");
    File.WriteAllText(exportAssetPath, """{"colors":[{"color":{"color-space":"srgb","components":{"alpha":"1.0","blue":"1.0","green":"0.0","red":"0.0"}},"idiom":"universal"}],"info":{"author":"xcode","version":1}}""");

    var editorChangedSource = "import SwiftUI\nstruct ContentView: View { var body: some View { Text(\"Updated in editor\") } }";
    ProjectZipExporter.WriteArchive(exportZipPath, editorChangedSource, exportTestRoot, exportViewPath);

    using (var zip = ZipFile.OpenRead(exportZipPath))
    {
        var names = zip.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
        Check(names.Contains("Sources/SwiftUIPreviewExport/Views/ContentView.swift"), "export keeps project-relative ContentView path");
        Check(names.Contains("Sources/SwiftUIPreviewExport/Models/Person.swift"), "export includes additional Swift files");
        Check(names.Contains("Sources/SwiftUIPreviewExport/App/MyApp.swift"), "export keeps original App entry point");
        Check(names.Contains("Sources/SwiftUIPreviewExport/Assets.xcassets/Accent.colorset/Contents.json"), "export copies asset catalog files");
        Check(names.Contains("project.yml") && names.Contains(".github/workflows/build-ipa.yml"), "export includes XcodeGen spec and macOS build workflow");
        var projectSpecEntry = zip.GetEntry("project.yml")!;
        using (var projectSpecReader = new StreamReader(projectSpecEntry.Open()))
        {
            var projectSpec = projectSpecReader.ReadToEnd();
            Check(projectSpec.Contains("ASSETCATALOG_COMPILER_APPICON_NAME: \"\"", StringComparison.Ordinal),
                "export disables optional AppIcon compilation when no app icon set exists");
        }
        var contentEntry = zip.GetEntry("Sources/SwiftUIPreviewExport/Views/ContentView.swift")!;
        using var reader = new StreamReader(contentEntry.Open());
        Check(reader.ReadToEnd().Contains("Updated in editor", StringComparison.Ordinal), "export uses latest unsaved editor source");
        Check(!names.Contains("Sources/SwiftUIPreviewExport/SwiftUIPreviewExportApp.swift"), "export avoids adding a duplicate @main app entry");
    }

    var iconCatalog = Path.Combine(exportTestRoot, "Assets.xcassets", "BrandIcon.appiconset");
    Directory.CreateDirectory(iconCatalog);
    ProjectZipExporter.WriteArchive(iconExportZipPath, editorChangedSource, exportTestRoot, exportViewPath);
    using (var iconZip = ZipFile.OpenRead(iconExportZipPath))
    {
        var projectSpec = iconZip.GetEntry("project.yml")!;
        using var projectReader = new StreamReader(projectSpec.Open());
        Check(projectReader.ReadToEnd().Contains("ASSETCATALOG_COMPILER_APPICON_NAME: \"BrandIcon\"", StringComparison.Ordinal),
            "export selects the app icon set name from project assets");
    }
}
finally
{
    var artifactPath = Environment.GetEnvironmentVariable("SWIFTUI_PREVIEW_EXPORT_TEST_ARTIFACT");
    if (!string.IsNullOrWhiteSpace(artifactPath) && File.Exists(exportZipPath))
    {
        var fullArtifactPath = Path.GetFullPath(artifactPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullArtifactPath)!);
        File.Copy(exportZipPath, fullArtifactPath, overwrite: true);
    }

    if (File.Exists(exportZipPath)) File.Delete(exportZipPath);
    if (File.Exists(iconExportZipPath)) File.Delete(iconExportZipPath);
    if (Directory.Exists(exportTestRoot)) Directory.Delete(exportTestRoot, true);
}


// App-session lifecycle and live App Switcher hit targets.
// Independent PreviewOS runtime: scene lifecycle, state bridge, layout and input.
var previewOSSource = """
import SwiftUI
struct ContentView: View {
    @State private var count = 0
    var body: some View {
        VStack(spacing: 12) {
            Text("Count: \(count)")
            Button("Add") {
                count += 1
            }
            Spacer()
        }
    }
}
""";
var previewOSRoot = new SwiftParser(previewOSSource).Parse();
var previewOSStack = previewOSRoot.Children[0];

var sessionRuntime = CreateIsolatedPreviewOSRuntime();
sessionRuntime.LoadScene(previewOSRoot);
sessionRuntime.Start();
Check(sessionRuntime.LaunchSystemApp("Settings"), "PreviewOS launches a Settings app session");
var settingsSession = sessionRuntime.ForegroundApp!;
Check(settingsSession.Definition.Id == "settings", "Settings session has a stable app identifier");
Check(sessionRuntime.LaunchSystemApp("Clock"), "PreviewOS launches a second system app session");
Check(sessionRuntime.AppSessions.Count == 3, "launching system apps preserves the initial Preview Studio and earlier app sessions");
Check(sessionRuntime.AppSessions.Single(x => x.Definition.Id == "settings").State ==
      PreviewOSAppSessionState.Suspended, "previous app session is suspended in background");
var clockSession = sessionRuntime.ForegroundApp!;
Check(PreviewOSSystemCompositor.TryHitAppSwitcherTarget(0.5, 132d / 874d + 0.02,
      sessionRuntime.AppSessions, out var selectedSession, out var closeSelected) &&
      selectedSession == clockSession.SessionId && !closeSelected,
      "App Switcher hit testing selects the most recently activated app card");
Check(sessionRuntime.ActivateAppSession(settingsSession.SessionId),
      "App Switcher can reactivate a suspended app session");
Check(sessionRuntime.ForegroundApp?.Definition.Id == "settings" &&
      sessionRuntime.DisplayMode == PreviewOSDisplayMode.SystemApp,
      "reactivated system app becomes the foreground surface");
Check(sessionRuntime.CloseAppSession(clockSession.SessionId),
      "App Switcher can close a background app session");
Check(sessionRuntime.AppSessions.All(x => x.SessionId != clockSession.SessionId),
      "closed app session is removed from the running-app list");
Check(sessionRuntime.ReturnHome() && sessionRuntime.ForegroundApp is null,
      "returning home suspends and clears the foreground app");
Check(sessionRuntime.DisplayMode == PreviewOSDisplayMode.HomeScreen,
      "return home changes the visible surface to the home screen");

// The HTML reference uses an upward card swipe as a real app-kill gesture.
var swipeKillRuntime = CreateIsolatedPreviewOSRuntime();
swipeKillRuntime.LoadScene(previewOSRoot);
swipeKillRuntime.Start();
swipeKillRuntime.LaunchSystemApp("Settings");
swipeKillRuntime.LaunchSystemApp("Clock");
var swipeKillTarget = swipeKillRuntime.AppSessions
    .OrderByDescending(x => x.LastActivatedAt).First();
Check(swipeKillRuntime.ShowAppSwitcher(), "App Switcher opens before swipe-to-close test");
var swipeStart = DateTimeOffset.UtcNow;
Check(swipeKillRuntime.Input.PointerDown(301, 0.50 * 402, 0.18 * 874, 402, 874, swipeStart),
    "App Switcher card swipe begins");
Check(swipeKillRuntime.Input.PointerUp(301, 0.50 * 402, 0.07 * 874, swipeStart.AddMilliseconds(260)),
    "App Switcher card swipe ends");
Check(swipeKillRuntime.AppSessions.All(x => x.SessionId != swipeKillTarget.SessionId),
    "swiping an App Switcher card upward closes that app session");
Check(swipeKillRuntime.DisplayMode == PreviewOSDisplayMode.AppSwitcher,
    "App Switcher remains open after dismissing an app card");

// Stateful built-in PreviewOS app interactions.
var appStateRuntime = CreateIsolatedPreviewOSRuntime();
appStateRuntime.LoadScene(previewOSRoot);
appStateRuntime.Start();
Check(appStateRuntime.ShowHomeScreen(), "PreviewOS opens its Home screen");
Check(appStateRuntime.ChangeHomeScreenPage(1) && appStateRuntime.HomeScreenPage == 1,
    "Home screen supports a second app page");
Check(appStateRuntime.BeginHomeScreenEditing(0) && appStateRuntime.HomeScreenEditing,
    "long press enters Home Screen icon editing mode");
var originalHomeOrder = appStateRuntime.CurrentHomeScreenApps.ToArray();
Check(appStateRuntime.MoveHomeScreenApp(0, 1) &&
      appStateRuntime.CurrentHomeScreenApps[1] == originalHomeOrder[0],
    "Home Screen icons can be reordered within the active page");
Check(appStateRuntime.EndHomeScreenEditing() && !appStateRuntime.HomeScreenEditing,
    "Home Screen editing mode exits cleanly");
Check(PreviewOSSystemCompositor.TryHitHomeSystemApp(0.12, 0.35, 1, out var pageOneApp) &&
      pageOneApp == "Clock", "second Home page hit testing launches the Clock icon");
Check(appStateRuntime.ToggleDynamicIsland() && appStateRuntime.DynamicIslandExpanded,
    "Dynamic Island expands from its interactive runtime state");
Check(appStateRuntime.ToggleDynamicIsland() && !appStateRuntime.DynamicIslandExpanded,
    "Dynamic Island collapses back to its compact state");
Check(appStateRuntime.ToggleDynamicIsland() && appStateRuntime.DynamicIslandExpanded,
    "Dynamic Island opens its expanded media surface");
var initialIslandTrack = appStateRuntime.CurrentMusicTrack;
Check(appStateRuntime.ChangeMusicTrack(1) &&
      appStateRuntime.CurrentMusicTrack != initialIslandTrack && appStateRuntime.MusicPlaying,
    "Dynamic Island next-track action changes the active track and starts playback");
Check(appStateRuntime.ToggleMusicPlayback() && !appStateRuntime.MusicPlaying,
    "Dynamic Island playback control pauses music");
Check(appStateRuntime.ToggleMusicPlayback() && appStateRuntime.MusicPlaying,
    "Dynamic Island playback control resumes music");
Check(appStateRuntime.ChangeMusicTrack(-1) && appStateRuntime.CurrentMusicTrack == initialIslandTrack,
    "Dynamic Island previous-track action returns to the prior track");
Check(appStateRuntime.ToggleDynamicIsland() && !appStateRuntime.DynamicIslandExpanded,
    "Dynamic Island media surface collapses after interaction");
Check(appStateRuntime.LaunchSystemApp("Calculator"), "Calculator opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.18, 0.437), "Calculator accepts a 7 key tap");
Check(appStateRuntime.HandleSystemAppTap(0.85, 0.615), "Calculator accepts an addition key tap");
Check(appStateRuntime.HandleSystemAppTap(0.39, 0.526), "Calculator accepts a 5 key tap");
Check(appStateRuntime.HandleSystemAppTap(0.62, 0.705), "Calculator accepts equals");
Console.WriteLine($"PREVIEWOS_CALCULATOR_RESULT: {appStateRuntime.SystemApps.CalculatorDisplay}");
Check(appStateRuntime.SystemApps.CalculatorDisplay == "12",
    "Calculator evaluates 7 + 5 and retains the result");
Check(appStateRuntime.LaunchSystemApp("Clock"), "Clock opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.40) && appStateRuntime.SystemApps.StopwatchRunning,
    "Clock stopwatch starts from its control");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.55) && !appStateRuntime.SystemApps.StopwatchRunning &&
      appStateRuntime.SystemApps.StopwatchElapsed == TimeSpan.Zero,
    "Clock stopwatch resets and stops");
Check(appStateRuntime.LaunchSystemApp("Notes"), "Notes opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.8, 0.18), "Notes creates a new note");
Check(appStateRuntime.AppendNoteText("Hello PreviewOS"), "Notes accepts keyboard text input");
Check(appStateRuntime.SystemApps.SelectedNoteBody == "Hello PreviewOS",
    "Notes retains the text entered into the selected note");
Check(appStateRuntime.HandleNoteKey("Enter") && appStateRuntime.HandleNoteKey("Back"),
    "Notes handles Enter and Backspace editing");
Check(appStateRuntime.LaunchSystemApp("Music"), "Music opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.42) && appStateRuntime.SystemApps.MusicPlaying,
    "Music play control toggles playback state");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.42) && !appStateRuntime.SystemApps.MusicPlaying,
    "Music pause control stops playback state");

Check(appStateRuntime.LaunchSystemApp("Photos"), "Photos opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.52, 0.42) && appStateRuntime.SystemApps.PhotoSelectedIndex == 4,
    "Photos selects an item from its library grid");
Check(appStateRuntime.LaunchSystemApp("Calendar"), "Calendar opens as a system app");
var originalMonth = appStateRuntime.SystemApps.CalendarMonth;
Check(appStateRuntime.HandleSystemAppTap(0.25, 0.22) &&
      appStateRuntime.SystemApps.CalendarMonth == originalMonth.AddMonths(-1),
    "Calendar navigates to the previous month");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.50),
    "Calendar accepts a date selection");
Check(appStateRuntime.LaunchSystemApp("Files"), "Files opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.28) &&
      appStateRuntime.SystemApps.FilesCurrentFolder == "iCloud Drive",
    "Files navigates into a folder");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.70) &&
      appStateRuntime.SystemApps.FilesNavigationDepth == 0,
    "Files navigates back to its root");
Check(appStateRuntime.LaunchSystemApp("Safari"), "Safari opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.82, 0.76) &&
      appStateRuntime.SystemApps.SafariTabCount == 2,
    "Safari adds a tab");
Check(appStateRuntime.HandleSystemAppTap(0.16, 0.76) &&
      appStateRuntime.SystemApps.SafariTabCount == 1,
    "Safari closes a tab without going below one");
Check(appStateRuntime.LaunchSystemApp("Camera"), "Camera opens as a system app");
Check(appStateRuntime.HandleSystemAppTap(0.5, 0.74) &&
      appStateRuntime.SystemApps.CameraCaptureCount == 1,
    "Camera increments its local capture count");
Check(appStateRuntime.HandleSystemAppTap(0.82, 0.74) &&
      appStateRuntime.SystemApps.CameraGridEnabled,
    "Camera toggles its composition grid");

var visualPrimitivesSample = """
VStack {
    LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())]) {
        ForEach(0..<4) { index in
            Circle().fill(.blue).stroke(.red, lineWidth: 2)
        }
    }
    LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)
}
""";
var visualPrimitivesRoot = new SwiftParser(visualPrimitivesSample).Parse();
var visualPrimitivesStack = visualPrimitivesRoot.Children[0];
var visualGridNode = visualPrimitivesStack.Children[0];
var visualShapeNode = visualGridNode.Children[0].Children[0];
var visualGradientNode = visualPrimitivesStack.Children[1];
Check(visualGridNode.GridItemCount == 2, "LazyVGrid records its GridItem column count");
Check(visualShapeNode.BackgroundColor == "#007AFF", "Shape fill color is parsed");
Check(visualShapeNode.StrokeColor == "#FF3B30" && visualShapeNode.StrokeWidth == 2, "Shape stroke color and line width are parsed");
Check(visualGradientNode.GradientColors.SequenceEqual(new[] { "#5856D6", "#000000" }), "Gradient color stops are parsed in source order");


var pickerSample = """
import SwiftUI
struct ContentView: View {
    @State private var selection = "Recent"
    var body: some View {
        Form {
            Picker("Sort", selection: $selection) {
                Text("Recent").tag("recent")
                Text("Popular").tag("popular")
                Text("Saved").tag("saved")
            }
        }
    }
}
""";
var pickerRoot = new SwiftParser(pickerSample).Parse();
var pickerForm = pickerRoot.Children[0];
Check(pickerForm.Type == "Form", "Picker form root is parsed");
var parsedPicker = pickerForm.Children[0];
Check(parsedPicker.Type == "Picker" && parsedPicker.BindingKey == "selection", "Picker selection binding is parsed");
Check(parsedPicker.Text == "Sort", "Picker title text is parsed");
Check(parsedPicker.Children.Count == 3 && parsedPicker.Children[2].Text == "Saved", "Picker option labels are parsed");
Check(parsedPicker.Children[1].TagValue == "popular", "Picker option tag values are retained for state binding");


var sliderSample = """
import SwiftUI
struct ContentView: View {
    @State private var amount = 0.25
    var body: some View {
        Slider(value: $amount, in: 0...1)
    }
}
""";
var sliderRoot = new SwiftParser(sliderSample).Parse();
var sliderNode = sliderRoot.Children[0];
Check(sliderNode.Type == "Slider" && sliderNode.BindingKey == "amount", "Slider state binding is parsed");
Check(sliderNode.MinimumValue == 0 && sliderNode.MaximumValue == 1, "Slider range bounds are parsed");
Check(sliderNode.StateStore?.TryGet("amount", out var sliderInitial) == true && Convert.ToDouble(sliderInitial) == 0.25, "Slider initial state value is loaded");


var buttonBuilderSample = """
import SwiftUI
struct ContentView: View {
    @State private var count = 0
    var body: some View {
        VStack {
            Button {
                count += 1
            } label: {
                Label("Add one", systemImage: "plus")
            }
            Button(action: {
                count += 2
            }, label: {
                Text("Add two")
            })
        }
    }
}
""";
var buttonBuilderRoot = new SwiftParser(buttonBuilderSample).Parse();
var buttonBuilderStack = buttonBuilderRoot.Children[0];
Check(buttonBuilderStack.Children[0].Type == "Button", "closure-first Button syntax is parsed");
Check(buttonBuilderStack.Children[0].ActionStatements.Count == 1, "closure-first Button action is captured");
Check(buttonBuilderStack.Children[0].Children[0].Type == "Label", "closure-first Button label view is parsed");
Check(buttonBuilderStack.Children[1].Type == "Button", "action: and label: Button initializer is parsed");
Check(buttonBuilderStack.Children[1].ActionStatements.Count == 1, "action: closure body is captured inside Button initializer");
Check(buttonBuilderStack.Children[1].Children[0].Text == "Add two", "label: closure content is parsed inside Button initializer");


var boundControlsSample = """
import SwiftUI
struct ContentView: View {
    @State private var secret = "initial"
    @State private var notes = "Draft"
    @State private var progress = 0.4
    var body: some View {
        Form {
            SecureField("Password", text: $secret)
            TextEditor(text: $notes)
            ProgressView(value: progress, total: 1)
            Slider(value: $progress, in: 0...1)
            DatePicker("Date", selection: $selectedDate)
        }
    }
}
""";
var boundControlsRoot = new SwiftParser(boundControlsSample).Parse();
var boundControls = boundControlsRoot.Children[0].Children;
Check(boundControls[0].Type == "SecureField" && boundControls[0].BindingKey == "secret", "SecureField binding is parsed");
Check(boundControls[1].Type == "TextEditor" && boundControls[1].BindingKey == "notes", "TextEditor binding is parsed");
Check(boundControls[2].Type == "ProgressView" && boundControls[2].BindingKey == "progress", "ProgressView state key is parsed");
Check(boundControls[3].Type == "Slider" && boundControls[3].BindingKey == "progress", "Slider state key is parsed");
Check(boundControls[4].Type == "DatePicker" && boundControls[4].BindingKey == "selectedDate", "DatePicker binding is parsed");


var navigationLabelSample = """
import SwiftUI
struct DetailView: View {
    var body: some View { Text("Destination") }
}
struct ContentView: View {
    var body: some View {
        NavigationStack {
            NavigationLink {
                DetailView()
            } label: {
                Label("Open detail", systemImage: "arrow.right")
            }
        }
    }
}
""";
var navigationLabelRoot = new SwiftParser(navigationLabelSample).Parse();
var navigationLabelStack = navigationLabelRoot.Children[0];
var navigationLabelNode = navigationLabelStack.Children[0];
Check(navigationLabelNode.Type == "NavigationLink", "closure-based NavigationLink node is parsed");
Check(navigationLabelNode.Children.Count == 2, "NavigationLink keeps destination and label as separate nodes");
Check(navigationLabelNode.Children[0].Type == "CustomView", "NavigationLink destination custom View is expanded");
Check(navigationLabelNode.Children[1].Children[0].Type == "Label", "NavigationLink label ViewBuilder is parsed");


var safeAreaGradientSample = """
ZStack {
    LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)
        .ignoresSafeArea()
    Text("Content")
}
""";
var safeAreaGradientRoot = new SwiftParser(safeAreaGradientSample).Parse();
var safeAreaBackground = safeAreaGradientRoot.Children[0].Children[0];
Check(safeAreaBackground.Type == "LinearGradient" && safeAreaBackground.IgnoresSafeArea,
    "ignoresSafeArea is retained on a full-screen background view");


var stepperSample = """
import SwiftUI
struct ContentView: View {
    @State private var quantity = 2
    var body: some View {
        Stepper("Quantity", value: $quantity, in: 1...5)
    }
}
""";
var stepperRoot = new SwiftParser(stepperSample).Parse();
var stepperNode = stepperRoot.Children[0];
Check(stepperNode.Type == "Stepper" && stepperNode.BindingKey == "quantity", "Stepper state binding is parsed");
Check(stepperNode.MinimumValue == 1 && stepperNode.MaximumValue == 5, "Stepper lower and upper limits are parsed");



var previewOSButton = previewOSStack.Children.Single(node => node.Type == "Button");
var previewOS = CreateIsolatedPreviewOSRuntime();
Check(previewOS.State == PreviewOSRuntimeState.Stopped, "PreviewOS starts in stopped lifecycle state");
Check(previewOS.Device.Name == "iPhone 17 Pro" && previewOS.Device.Scale == 3, "PreviewOS device profile is available");
previewOS.LoadScene(previewOSRoot);
Check(previewOS.State == PreviewOSRuntimeState.Booting, "loading a scene enters booting state");
previewOS.Start();
Check(previewOS.State == PreviewOSRuntimeState.Running, "PreviewOS transitions to running");
Check(previewOS.LastLayout is not null && previewOS.LastLayout.NodeCount >= 4, "PreviewOS creates an independent layout snapshot");
Check(previewOS.LastLayout!.SafeAreaFrame.Y == 62, "PreviewOS applies the device top safe area");
Check(previewOS.LastLayout.SafeAreaFrame.Height == 778, "PreviewOS applies the device bottom safe area");
Check(previewOS.InvokeAction(previewOSButton), "PreviewOS routes button action into restricted state evaluator");
Check(previewOSButton.StateStore?.TryGet("count", out var previewOSCount) == true &&
      Convert.ToInt32(previewOSCount) == 1, "PreviewOS action updates @State without executing arbitrary Swift");
Check(previewOS.SetBinding(previewOSButton.StateStore, "count", 9), "PreviewOS accepts state binding updates while running");
Check(previewOSButton.StateStore?.TryGet("count", out previewOSCount) == true &&
      Convert.ToInt32(previewOSCount) == 9, "PreviewOS binding bridge stores the new value");
previewOS.Pause();
Check(previewOS.State == PreviewOSRuntimeState.Paused, "PreviewOS can pause");
Check(!previewOS.InvokeAction(previewOSButton), "paused PreviewOS rejects app actions");
previewOS.Resume();
Check(previewOS.State == PreviewOSRuntimeState.Running, "PreviewOS can resume");
Check(previewOS.Events.Count >= 6, "PreviewOS keeps a bounded runtime event log");
previewOS.Stop();
Check(previewOS.State == PreviewOSRuntimeState.Stopped && previewOS.Root is null, "PreviewOS cleanly detaches a scene");

var previewOSInput = new PreviewOSInputRouter();
var previewOSInputEvents = new List<PreviewOSInputEvent>();
previewOSInput.Routed += previewOSInputEvents.Add;
var previewOSInputStart = DateTimeOffset.Parse("2026-12-28T09:00:00+09:00");
Check(previewOSInput.PointerDown(1, 100, 200, 402, 874, previewOSInputStart), "PreviewOS accepts a normalized pointer-down");
Check(previewOSInput.PointerUp(1, 100, 200, previewOSInputStart.AddMilliseconds(120)), "PreviewOS accepts pointer-up");
Check(previewOSInputEvents.Last().Gesture == PreviewOSGesture.Tap, "PreviewOS recognizes a tap gesture");
Check(Math.Abs(previewOSInputEvents.Last().NormalizedX - (100d / 402d)) < 0.0001, "PreviewOS maps host coordinates to device-relative points");
Check(previewOSInput.PointerDown(2, 20, 20, 402, 874, previewOSInputStart), "PreviewOS starts a second pointer stream");
Check(previewOSInput.PointerUp(2, 200, 20, previewOSInputStart.AddMilliseconds(180)), "PreviewOS ends a swipe pointer stream");
Check(previewOSInputEvents.Last().Gesture == PreviewOSGesture.Swipe, "PreviewOS recognizes a swipe gesture");
Check(previewOSInput.PointerDown(3, 50, 50, 402, 874, previewOSInputStart), "PreviewOS starts a long-press pointer stream");
Check(previewOSInput.PointerUp(3, 50, 50, previewOSInputStart.AddMilliseconds(700)), "PreviewOS ends a long-press pointer stream");
Check(previewOSInputEvents.Last().Gesture == PreviewOSGesture.LongPress, "PreviewOS recognizes a long press");
Check(!previewOSInput.PointerDown(4, 0, 0, 0, 874, previewOSInputStart), "PreviewOS rejects invalid device dimensions");
Check(previewOSInput.PointerCancel(99, previewOSInputStart) == false, "PreviewOS ignores cancellation for an unknown pointer");


// PreviewOS system shell: home navigation, app foregrounding and Control Center.
var previewOSSystem = CreateIsolatedPreviewOSRuntime();
previewOSSystem.LoadScene(previewOSRoot);
previewOSSystem.Start();
var systemInputTime = DateTimeOffset.Parse("2026-12-28T09:10:00+09:00");
Check(previewOSSystem.DisplayMode == PreviewOSDisplayMode.App, "PreviewOS opens a loaded preview in the app foreground");
Check(previewOSSystem.ForegroundApp?.Definition.Id == "preview-studio",
    "starting PreviewOS registers the initial Preview Studio app session");
Check(previewOSSystem.Input.PointerDown(20, 200, 0.95 * 874, 402, 874, systemInputTime),
    "PreviewOS accepts a bottom-edge home gesture start");
Check(previewOSSystem.Input.PointerUp(20, 200, 0.70 * 874, systemInputTime.AddMilliseconds(180)),
    "PreviewOS completes the bottom-edge home gesture");
Check(previewOSSystem.DisplayMode == PreviewOSDisplayMode.HomeScreen,
    "bottom-edge swipe returns to the independent PreviewOS home screen");
Check(previewOSSystem.Input.PointerDown(21, 0.14 * 402, 0.36 * 874, 402, 874, systemInputTime.AddSeconds(1)),
    "PreviewOS accepts a home-screen app icon tap");
Check(previewOSSystem.Input.PointerUp(21, 0.14 * 402, 0.36 * 874, systemInputTime.AddMilliseconds(1100)),
    "PreviewOS completes the home-screen app icon tap");
Check(previewOSSystem.DisplayMode == PreviewOSDisplayMode.App,
    "tapping the Preview icon foregrounds the SwiftUI preview app");
Check(previewOSSystem.Input.PointerDown(22, 0.9 * 402, 0.04 * 874, 402, 874, systemInputTime.AddSeconds(2)),
    "PreviewOS accepts a top-right system gesture");
Check(previewOSSystem.Input.PointerUp(22, 0.9 * 402, 0.23 * 874, systemInputTime.AddMilliseconds(2180)),
    "PreviewOS completes the Control Center swipe");
Check(previewOSSystem.DisplayMode == PreviewOSDisplayMode.ControlCenter,
    "top-right swipe opens PreviewOS Control Center");
Check(previewOSSystem.WifiEnabled, "PreviewOS Wi-Fi starts enabled");
Check(previewOSSystem.Input.PointerDown(23, 0.25 * 402, 0.145 * 874, 402, 874, systemInputTime.AddSeconds(3)),
    "PreviewOS accepts a Control Center toggle tap");
Check(previewOSSystem.Input.PointerUp(23, 0.25 * 402, 0.145 * 874, systemInputTime.AddMilliseconds(3100)),
    "PreviewOS completes a Control Center toggle tap");
Check(!previewOSSystem.WifiEnabled,
    "Control Center tap toggles Wi-Fi state through the runtime");
var wifiDetailStart = systemInputTime.AddSeconds(3.1);
Check(previewOSSystem.Input.PointerDown(33, 0.25 * 402, 0.145 * 874, 402, 874, wifiDetailStart),
    "Control Center begins a long press on the Wi-Fi tile");
Check(previewOSSystem.Input.PointerUp(33, 0.25 * 402, 0.145 * 874, wifiDetailStart.AddMilliseconds(720)),
    "Control Center completes a long press on the Wi-Fi tile");
Check(previewOSSystem.ControlCenterDetail == "wifi",
    "Long-pressing Wi-Fi opens its dedicated detail surface");
var wifiDetailState = previewOSSystem.WifiEnabled;
Check(previewOSSystem.Input.PointerDown(34, 0.50 * 402, 0.40 * 874, 402, 874, wifiDetailStart.AddSeconds(1)),
    "Wi-Fi detail action tap begins");
Check(previewOSSystem.Input.PointerUp(34, 0.50 * 402, 0.40 * 874, wifiDetailStart.AddSeconds(1).AddMilliseconds(80)),
    "Wi-Fi detail action tap ends");
Check(previewOSSystem.WifiEnabled != wifiDetailState,
    "Wi-Fi detail action updates the same shared system setting");
Check(previewOSSystem.Input.PointerDown(35, 0.50 * 402, 0.06 * 874, 402, 874, wifiDetailStart.AddSeconds(2)),
    "Wi-Fi detail back tap begins");
Check(previewOSSystem.Input.PointerUp(35, 0.50 * 402, 0.06 * 874, wifiDetailStart.AddSeconds(2).AddMilliseconds(80)),
    "Wi-Fi detail back tap ends");
Check(previewOSSystem.ControlCenterDetail is null,
    "Wi-Fi detail back navigation restores the Control Center overview");
var bluetoothDetailStart = wifiDetailStart.AddSeconds(3);
Check(previewOSSystem.Input.PointerDown(36, 0.75 * 402, 0.145 * 874, 402, 874, bluetoothDetailStart),
    "Control Center begins a long press on the Bluetooth tile");
Check(previewOSSystem.Input.PointerUp(36, 0.75 * 402, 0.145 * 874, bluetoothDetailStart.AddMilliseconds(720)),
    "Control Center completes a long press on the Bluetooth tile");
Check(previewOSSystem.ControlCenterDetail == "bluetooth",
    "Long-pressing Bluetooth opens its dedicated detail surface");
var bluetoothDetailState = previewOSSystem.BluetoothEnabled;
Check(previewOSSystem.Input.PointerDown(37, 0.50 * 402, 0.40 * 874, 402, 874, bluetoothDetailStart.AddSeconds(1)),
    "Bluetooth detail action tap begins");
Check(previewOSSystem.Input.PointerUp(37, 0.50 * 402, 0.40 * 874, bluetoothDetailStart.AddSeconds(1).AddMilliseconds(80)),
    "Bluetooth detail action tap ends");
Check(previewOSSystem.BluetoothEnabled != bluetoothDetailState,
    "Bluetooth detail action updates the shared simulated device state");
Check(previewOSSystem.Input.PointerDown(38, 0.50 * 402, 0.06 * 874, 402, 874, bluetoothDetailStart.AddSeconds(2)),
    "Bluetooth detail back tap begins");
Check(previewOSSystem.Input.PointerUp(38, 0.50 * 402, 0.06 * 874, bluetoothDetailStart.AddSeconds(2).AddMilliseconds(80)),
    "Bluetooth detail back tap ends");
Check(previewOSSystem.ControlCenterDetail is null,
    "Bluetooth detail back navigation restores the Control Center overview");
var initialBrightness = previewOSSystem.Brightness;
var brightnessTapTime = bluetoothDetailStart.AddSeconds(3);
Check(previewOSSystem.Input.PointerDown(25, 0.27 * 402, 0.55 * 874, 402, 874, brightnessTapTime),
    "PreviewOS accepts a brightness slider tap at a higher track position");
Check(previewOSSystem.Input.PointerUp(25, 0.27 * 402, 0.55 * 874, brightnessTapTime.AddMilliseconds(80)),
    "PreviewOS completes a brightness slider tap");
Check(previewOSSystem.Brightness > initialBrightness,
    "Control Center brightness updates from the selected track position");
var initialVolume = previewOSSystem.Volume;
var volumeTapTime = brightnessTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(26, 0.68 * 402, 0.55 * 874, 402, 874, volumeTapTime),
    "PreviewOS accepts a volume slider tap");
Check(previewOSSystem.Input.PointerUp(26, 0.68 * 402, 0.55 * 874, volumeTapTime.AddMilliseconds(80)),
    "PreviewOS completes a volume slider tap");
Check(previewOSSystem.Volume > initialVolume,
    "Control Center volume updates from the selected track position");
var bluetoothBeforeTileTap = previewOSSystem.BluetoothEnabled;
var bluetoothToggleTime = volumeTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(27, 0.75 * 402, 0.145 * 874, 402, 874, bluetoothToggleTime),
    "PreviewOS accepts a Bluetooth tile tap");
Check(previewOSSystem.Input.PointerUp(27, 0.75 * 402, 0.145 * 874, bluetoothToggleTime.AddMilliseconds(80)),
    "PreviewOS completes a Bluetooth tile tap");
Check(previewOSSystem.BluetoothEnabled != bluetoothBeforeTileTap,
    "Control Center toggles Bluetooth independently of Wi-Fi and other controls");
var flashlightBefore = previewOSSystem.FlashlightEnabled;
var flashlightTapTime = bluetoothToggleTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(39, 0.25 * 402, 0.355 * 874, 402, 874, flashlightTapTime),
    "Control Center accepts a Flashlight quick-control tap");
Check(previewOSSystem.Input.PointerUp(39, 0.25 * 402, 0.355 * 874, flashlightTapTime.AddMilliseconds(80)),
    "Control Center completes a Flashlight quick-control tap");
Check(previewOSSystem.FlashlightEnabled != flashlightBefore,
    "Flashlight quick control updates its persisted PreviewOS state");
var notificationsBefore = previewOSSystem.NotificationsEnabled;
var notificationsTapTime = flashlightTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(40, 0.75 * 402, 0.355 * 874, 402, 874, notificationsTapTime),
    "Control Center accepts a Notifications quick-control tap");
Check(previewOSSystem.Input.PointerUp(40, 0.75 * 402, 0.355 * 874, notificationsTapTime.AddMilliseconds(80)),
    "Control Center completes a Notifications quick-control tap");
Check(previewOSSystem.NotificationsEnabled != notificationsBefore,
    "Notifications quick control updates its persisted PreviewOS state");
Check(!previewOSSystem.ShowNotificationCenter(),
    "Disabling notifications suppresses the simulated Notification Center surface");
var notificationsRestoreTime = notificationsTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(41, 0.75 * 402, 0.355 * 874, 402, 874, notificationsRestoreTime),
    "Control Center accepts a Notifications re-enable tap");
Check(previewOSSystem.Input.PointerUp(41, 0.75 * 402, 0.355 * 874, notificationsRestoreTime.AddMilliseconds(80)),
    "Control Center completes a Notifications re-enable tap");
Check(previewOSSystem.NotificationsEnabled,
    "Notifications can be re-enabled from Control Center");
var airplaneTapTime = notificationsRestoreTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(28, 0.25 * 402, 0.245 * 874, 402, 874, airplaneTapTime),
    "PreviewOS accepts an Airplane Mode tile tap");
Check(previewOSSystem.Input.PointerUp(28, 0.25 * 402, 0.245 * 874, airplaneTapTime.AddMilliseconds(80)),
    "PreviewOS completes an Airplane Mode tile tap");
Check(previewOSSystem.AirplaneModeEnabled && !previewOSSystem.WifiEnabled,
    "Airplane Mode enables and disables Wi-Fi in the preview system state");
var focusTapTime = airplaneTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(29, 0.75 * 402, 0.245 * 874, 402, 874, focusTapTime),
    "PreviewOS accepts a Focus tile tap");
Check(previewOSSystem.Input.PointerUp(29, 0.75 * 402, 0.245 * 874, focusTapTime.AddMilliseconds(80)),
    "PreviewOS completes a Focus tile tap");
Check(previewOSSystem.FocusEnabled,
    "Control Center toggles Focus mode state");
var focusDisableTime = focusTapTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(30, 0.75 * 402, 0.245 * 874, 402, 874, focusDisableTime),
    "PreviewOS accepts a second Focus tile tap");
Check(previewOSSystem.Input.PointerUp(30, 0.75 * 402, 0.245 * 874, focusDisableTime.AddMilliseconds(80)),
    "PreviewOS completes a second Focus tile tap");
Check(!previewOSSystem.FocusEnabled,
    "Control Center can disable Focus mode after enabling it");
var airplaneDisableTime = focusDisableTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(31, 0.25 * 402, 0.245 * 874, 402, 874, airplaneDisableTime),
    "PreviewOS accepts an Airplane Mode disable tap");
Check(previewOSSystem.Input.PointerUp(31, 0.25 * 402, 0.245 * 874, airplaneDisableTime.AddMilliseconds(80)),
    "PreviewOS completes an Airplane Mode disable tap");
Check(!previewOSSystem.AirplaneModeEnabled,
    "Airplane Mode can be switched off independently");
var wifiRestoreTime = airplaneDisableTime.AddSeconds(1);
Check(previewOSSystem.Input.PointerDown(32, 0.25 * 402, 0.145 * 874, 402, 874, wifiRestoreTime),
    "PreviewOS accepts a Wi-Fi re-enable tap");
Check(previewOSSystem.Input.PointerUp(32, 0.25 * 402, 0.145 * 874, wifiRestoreTime.AddMilliseconds(80)),
    "PreviewOS completes a Wi-Fi re-enable tap");
Check(previewOSSystem.WifiEnabled && !previewOSSystem.AirplaneModeEnabled,
    "Wi-Fi can be re-enabled after Airplane Mode is disabled");

// Advanced PreviewOS system surfaces: notification flow, app switcher,
// home-screen app launch, system Settings and lock/unlock lifecycle.
var advancedSystemRuntime = CreateIsolatedPreviewOSRuntime();
advancedSystemRuntime.LoadScene(previewOSRoot);
advancedSystemRuntime.Start();
var advancedSystemTime = DateTimeOffset.Parse("2026-12-28T10:00:00+09:00");

Check(advancedSystemRuntime.Input.PointerDown(40, 0.25 * 402, 0.04 * 874,
        402, 874, advancedSystemTime),
    "PreviewOS accepts an upper-left notification gesture start");
Check(advancedSystemRuntime.Input.PointerUp(40, 0.25 * 402, 0.24 * 874,
        advancedSystemTime.AddMilliseconds(180)),
    "PreviewOS completes the upper-left notification gesture");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.NotificationCenter,
    "upper-left edge swipe opens the Notification Center surface");

Check(advancedSystemRuntime.Input.PointerDown(41, 0.5 * 402, 0.48 * 874,
        402, 874, advancedSystemTime.AddSeconds(1)),
    "PreviewOS accepts a Notification Center dismissal gesture");
Check(advancedSystemRuntime.Input.PointerUp(41, 0.5 * 402, 0.20 * 874,
        advancedSystemTime.AddMilliseconds(1180)),
    "PreviewOS completes the Notification Center dismissal gesture");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.App,
    "upward swipe dismisses Notification Center and restores the foreground app");

Check(advancedSystemRuntime.Input.PointerDown(42, 0.5 * 402, 0.95 * 874,
        402, 874, advancedSystemTime.AddSeconds(2)),
    "PreviewOS accepts a long bottom-edge App Switcher gesture");
Check(advancedSystemRuntime.Input.PointerUp(42, 0.5 * 402, 0.56 * 874,
        advancedSystemTime.AddMilliseconds(2700)),
    "PreviewOS completes the long bottom-edge App Switcher gesture");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.AppSwitcher,
    "long bottom-edge swipe opens the App Switcher surface");

Check(advancedSystemRuntime.Input.PointerDown(43, 0.5 * 402, 0.20 * 874,
        402, 874, advancedSystemTime.AddSeconds(3)),
    "PreviewOS accepts a tap on the App Switcher app card");
Check(advancedSystemRuntime.Input.PointerUp(43, 0.5 * 402, 0.20 * 874,
        advancedSystemTime.AddMilliseconds(3110)),
    "PreviewOS completes a tap on the App Switcher app card");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.App,
    "tapping the App Switcher card reopens the SwiftUI preview app");

Check(advancedSystemRuntime.ShowHomeScreen(),
    "PreviewOS can return to Home from the active app");
Check(PreviewOSSystemCompositor.TryHitHomeSystemApp(0.88, 0.36, out var homeApp) &&
      homeApp == "Settings",
    "PreviewOS home-screen hit testing identifies the Settings icon");
Check(advancedSystemRuntime.Input.PointerDown(44, 0.88 * 402, 0.36 * 874,
        402, 874, advancedSystemTime.AddSeconds(4)),
    "PreviewOS accepts a Home-screen Settings icon tap");
Check(advancedSystemRuntime.Input.PointerUp(44, 0.88 * 402, 0.36 * 874,
        advancedSystemTime.AddMilliseconds(4110)),
    "PreviewOS completes the Home-screen Settings icon tap");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.SystemApp &&
      advancedSystemRuntime.ActiveSystemAppName == "Settings",
    "tapping Settings opens the PreviewOS system-app surface");

Check(PreviewOSSystemCompositor.TryHitSettingsRow(300d / 874d, out var wifiRow) &&
      wifiRow == "wifi", "PreviewOS hit testing identifies the Wi-Fi Settings row");
Check(PreviewOSSystemCompositor.TryHitSettingsRow(330d / 874d, out var bluetoothRow) &&
      bluetoothRow == "bluetooth", "PreviewOS hit testing identifies the Bluetooth Settings row");
Check(PreviewOSSystemCompositor.TryHitSettingsRow(560d / 874d, out var focusRow) &&
      focusRow == "focus", "PreviewOS hit testing identifies the Focus Settings row");
var wifiBeforeSettingsTap = advancedSystemRuntime.WifiEnabled;
Check(advancedSystemRuntime.Input.PointerDown(47, 0.45 * 402, 300, 402, 874,
        advancedSystemTime.AddSeconds(4.5)), "PreviewOS accepts a Wi-Fi Settings row tap");
Check(advancedSystemRuntime.Input.PointerUp(47, 0.45 * 402, 300, advancedSystemTime.AddMilliseconds(4610)),
    "PreviewOS completes a Wi-Fi Settings row tap");
Check(advancedSystemRuntime.WifiEnabled != wifiBeforeSettingsTap &&
      advancedSystemRuntime.Events.Any(item => item.Kind == "settings.changed"),
    "Settings row tap changes the live Wi-Fi state and records the event");
Check(advancedSystemRuntime.Input.PointerDown(48, 0.45 * 402, 600, 402, 874,
        advancedSystemTime.AddSeconds(4.7)), "PreviewOS accepts a General Settings row tap");
Check(advancedSystemRuntime.Input.PointerUp(48, 0.45 * 402, 600,
        advancedSystemTime.AddMilliseconds(4810)), "PreviewOS completes a General Settings row tap");
Check(advancedSystemRuntime.ActiveSystemAppName == "General",
    "General Settings row opens its own system-app detail surface");
Check(advancedSystemRuntime.Input.PointerDown(49, 0.50 * 402, 0.20 * 874, 402, 874, advancedSystemTime.AddSeconds(4.9)), "Settings back tap begins");
Check(advancedSystemRuntime.Input.PointerUp(49, 0.50 * 402, 0.20 * 874, advancedSystemTime.AddMilliseconds(5010)), "Settings back tap ends");
Check(advancedSystemRuntime.ActiveSystemAppName == "Settings", "Settings detail returns to its root");
Check(advancedSystemRuntime.Input.PointerDown(50, 0.50 * 402, 490, 402, 874, advancedSystemTime.AddSeconds(5.2)), "Display settings tap begins");
Check(advancedSystemRuntime.Input.PointerUp(50, 0.50 * 402, 490, advancedSystemTime.AddMilliseconds(5310)), "Display settings tap ends");
Check(advancedSystemRuntime.ActiveSystemAppName == "Display & Brightness", "Display & Brightness opens its detail page");
var brightnessBeforeDetailTap = advancedSystemRuntime.Brightness;
Check(advancedSystemRuntime.Input.PointerDown(51, 0.80 * 402, 0.39 * 874, 402, 874, advancedSystemTime.AddSeconds(5.4)), "Brightness tap begins");
Check(advancedSystemRuntime.Input.PointerUp(51, 0.80 * 402, 0.39 * 874, advancedSystemTime.AddMilliseconds(5510)), "Brightness tap ends");
Check(advancedSystemRuntime.Brightness != brightnessBeforeDetailTap &&
      advancedSystemRuntime.Events.Any(item => item.Kind == "settings.changed"),
    "Settings brightness control updates shared runtime state and records the change");
Check(advancedSystemRuntime.ShowControlCenter(), "Control Center opens after Settings changes");
var wifiBeforeControlCenterTap = advancedSystemRuntime.WifiEnabled;
Check(advancedSystemRuntime.Input.PointerDown(52, 0.25 * 402, 0.14 * 874, 402, 874, advancedSystemTime.AddSeconds(5.7)), "Control Center Wi-Fi tap begins");
Check(advancedSystemRuntime.Input.PointerUp(52, 0.25 * 402, 0.14 * 874, advancedSystemTime.AddMilliseconds(5810)), "Control Center Wi-Fi tap ends");
Check(advancedSystemRuntime.WifiEnabled != wifiBeforeControlCenterTap && advancedSystemRuntime.Events.Any(item => item.Kind == "settings.synced"), "Control Center updates shared Wi-Fi state and records synchronization");
var controlSliderStart = advancedSystemTime.AddSeconds(5.9);
Check(advancedSystemRuntime.Input.PointerDown(53, 0.27 * 402, 0.72 * 874,
        402, 874, controlSliderStart),
    "Control Center brightness slider drag begins");
Check(advancedSystemRuntime.ControlCenterSliderActive,
    "Control Center recognizes an active brightness slider gesture");
var brightnessAtDragStart = advancedSystemRuntime.Brightness;
Check(advancedSystemRuntime.Input.PointerMove(53, 0.27 * 402, 0.60 * 874,
        controlSliderStart.AddMilliseconds(90)),
    "Control Center tracks continuous brightness slider movement");
Check(Math.Abs(advancedSystemRuntime.Brightness - brightnessAtDragStart) > 0.05,
    "Brightness updates while the pointer is moving, before release");
Check(advancedSystemRuntime.Input.PointerUp(53, 0.27 * 402, 0.60 * 874,
        controlSliderStart.AddMilliseconds(160)),
    "Control Center brightness slider drag ends");
Check(!advancedSystemRuntime.ControlCenterSliderActive,
    "Control Center clears its slider tracking state after release");


Check(advancedSystemRuntime.Input.PointerDown(44, 0.50 * 402, 0.90 * 874,
        402, 874, advancedSystemTime.AddMilliseconds(4900)),
    "Control Center dismissal swipe begins before testing the Settings lock action");
Check(advancedSystemRuntime.Input.PointerUp(44, 0.50 * 402, 0.70 * 874,
        advancedSystemTime.AddMilliseconds(5000)),
    "Control Center dismissal swipe restores the foreground Settings app");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.SystemApp &&
      advancedSystemRuntime.ActiveSystemAppName == "Settings",
    "Dismissing Control Center restores the Settings foreground app");
Check(PreviewOSSystemCompositor.TryHitSystemAppAction(0.20, out var lockAction) &&
      lockAction == "lock",
    "PreviewOS Settings hit testing exposes the Lock Device action");
Check(advancedSystemRuntime.Input.PointerDown(45, 0.50 * 402, 0.20 * 874,
        402, 874, advancedSystemTime.AddSeconds(5)),
    "PreviewOS accepts a Settings Lock Device action tap");
Check(advancedSystemRuntime.Input.PointerUp(45, 0.50 * 402, 0.20 * 874,
        advancedSystemTime.AddMilliseconds(5110)),
    "PreviewOS completes the Settings Lock Device action tap");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.LockScreen,
    "Settings can move PreviewOS into the Lock Screen surface");

Check(advancedSystemRuntime.Input.PointerDown(46, 0.50 * 402, 0.50 * 874,
        402, 874, advancedSystemTime.AddSeconds(6)),
    "PreviewOS accepts a Lock Screen unlock tap");
Check(advancedSystemRuntime.Input.PointerUp(46, 0.50 * 402, 0.50 * 874,
        advancedSystemTime.AddMilliseconds(6110)),
    "PreviewOS completes the Lock Screen unlock tap");
Check(advancedSystemRuntime.DisplayMode == PreviewOSDisplayMode.App,
    "tapping the Lock Screen unlocks and restores the preview app");
Check(advancedSystemRuntime.Events.Any(item => item.Kind == "system.notifications.opened") &&
      advancedSystemRuntime.Events.Any(item => item.Kind == "system.app_switcher.opened") &&
      advancedSystemRuntime.Events.Any(item => item.Kind == "system.locked") &&
      advancedSystemRuntime.Events.Any(item => item.Kind == "system.unlocked"),
    "PreviewOS event history records advanced system-surface transitions");

Check(previewOSSystem.Input.PointerDown(24, 0.5 * 402, 0.92 * 874, 402, 874, systemInputTime.AddSeconds(5)),
    "PreviewOS accepts a swipe-up dismissal start");
Check(previewOSSystem.Input.PointerUp(24, 0.5 * 402, 0.70 * 874, systemInputTime.AddMilliseconds(5180)),
    "PreviewOS completes the Control Center dismissal swipe");
Check(previewOSSystem.DisplayMode == PreviewOSDisplayMode.App,
    "swipe-up dismisses Control Center and returns to the foreground app");

var previewOSTabRoot = new UiNode { Type = "TabView" };
var firstTab = new UiNode { Type = "VStack", TabTitle = "Home" };
firstTab.Children.Add(new UiNode { Type = "Text", Text = "Home content" });
var secondTab = new UiNode { Type = "VStack", TabTitle = "Settings" };
secondTab.Children.Add(new UiNode { Type = "Text", Text = "Settings content" });
previewOSTabRoot.Children.Add(firstTab);
previewOSTabRoot.Children.Add(secondTab);
var previewOSTabRuntime = CreateIsolatedPreviewOSRuntime();
previewOSTabRuntime.LoadScene(previewOSTabRoot);
previewOSTabRuntime.Start();
Check(previewOSTabRuntime.LastLayout?.Root.Source == firstTab, "PreviewOS lays out the initially selected TabView screen");
Check(previewOSTabRuntime.LastLayout?.SafeAreaFrame.Height == 720,
    "PreviewOS reserves the system tab bar height outside the TabView content area");
var tabBarInputTime = DateTimeOffset.Parse("2026-12-28T09:20:00+09:00");
Check(previewOSTabRuntime.Input.PointerDown(30, 0.75 * 402, 0.92 * 874, 402, 874, tabBarInputTime),
    "PreviewOS receives a tab bar press on the full device surface");
Check(previewOSTabRuntime.Input.PointerUp(30, 0.75 * 402, 0.92 * 874, tabBarInputTime.AddMilliseconds(120)),
    "PreviewOS completes a system tab bar tap");
Check(previewOSTabRuntime.SelectedTabIndex == 1, "PreviewOS selects a tab from the rendered system tab bar");
Check(previewOSTabRuntime.LastLayout?.Root.Source == secondTab, "PreviewOS lays out only the selected TabView screen");
var tabDragStart = tabBarInputTime.AddSeconds(1);
Check(previewOSTabRuntime.Input.PointerDown(31, 0.20 * 402, 0.92 * 874, 402, 874, tabDragStart),
    "PreviewOS begins a tab bar lens drag");
Check(previewOSTabRuntime.TabBarLensActive,
    "PreviewOS activates the Liquid Glass tab magnification lens while pressed");
Check(previewOSTabRuntime.Input.PointerMove(31, 0.80 * 402, 0.92 * 874, tabDragStart.AddMilliseconds(90)),
    "PreviewOS tracks finger movement across the tab bar");
Check(previewOSTabRuntime.TabBarLensX > 0.79 && previewOSTabRuntime.SelectedTabIndex == 1,
    "PreviewOS moves the lens and updates the selected tab under the finger");
Check(previewOSTabRuntime.Input.PointerUp(31, 0.80 * 402, 0.92 * 874, tabDragStart.AddMilliseconds(140)),
    "PreviewOS ends the tab bar lens drag");
Check(!previewOSTabRuntime.TabBarLensActive,
    "PreviewOS dismisses the magnification lens after release");

var previewOSConditionalState = new PreviewStateStore();
previewOSConditionalState.Set("isReady", true);
var previewOSConditional = new UiNode
{
    Type = "Conditional",
    ConditionExpression = "isReady",
    StateStore = previewOSConditionalState
};
var previewOSReadyBranch = new UiNode { Type = "VStack" };
previewOSReadyBranch.Children.Add(new UiNode { Type = "Text", Text = "Ready" });
var previewOSLoadingBranch = new UiNode { Type = "VStack" };
previewOSLoadingBranch.Children.Add(new UiNode { Type = "Text", Text = "Loading" });
previewOSConditional.Children.Add(previewOSReadyBranch);
previewOSConditional.Children.Add(previewOSLoadingBranch);
var previewOSConditionSnapshot = new PreviewOSLayoutEngine().Layout(
    previewOSConditional, PreviewOSDeviceProfile.IPhone17Pro);
Check(previewOSConditionSnapshot.Root.Source == previewOSReadyBranch,
    "PreviewOS resolves the active if/else branch before layout");

var previewOSForEachStore = new PreviewStateStore();
previewOSForEachStore.Set("items", new List<object?> { "A", "B", "C" });
var previewOSForEach = new UiNode
{
    Type = "ForEach",
    CollectionKey = "items",
    ItemVariable = "item",
    StateStore = previewOSForEachStore
};
previewOSForEach.Children.Add(new UiNode { Type = "Text", Text = "Item" });
var previewOSForEachSnapshot = new PreviewOSLayoutEngine().Layout(
    previewOSForEach, PreviewOSDeviceProfile.IPhone17Pro);
Check(previewOSForEachSnapshot.Root.Children.Count == 3,
    "PreviewOS expands static collection items into repeated layout nodes");


var previewOSFullBleedRoot = new UiNode
{
    Type = "Color",
    IgnoresSafeArea = true,
    ForegroundColor = "#121212"
};
var previewOSFullBleed = new PreviewOSLayoutEngine().Layout(
    previewOSFullBleedRoot, PreviewOSDeviceProfile.IPhone17Pro);
Check(previewOSFullBleed.SafeAreaFrame.Y == 0 && previewOSFullBleed.SafeAreaFrame.Height == 874,
    "PreviewOS removes safe-area insets for a root ignoresSafeArea view");

var previewOSNavigation = new UiNode
{
    Type = "NavigationStack",
    NavigationContext = new PreviewNavigationContext()
};
var previewOSNavigationInitial = new UiNode { Type = "VStack" };
previewOSNavigationInitial.Children.Add(new UiNode { Type = "Text", Text = "Initial" });
var previewOSNavigationDestination = new UiNode { Type = "VStack" };
previewOSNavigationDestination.Children.Add(new UiNode { Type = "Text", Text = "Destination" });
previewOSNavigation.Children.Add(previewOSNavigationInitial);
previewOSNavigation.NavigationContext.Navigate(previewOSNavigationDestination);
var previewOSNavigationLayout = new PreviewOSLayoutEngine().Layout(
    previewOSNavigation, PreviewOSDeviceProfile.IPhone17Pro);
Check(previewOSNavigationLayout.Root.Children[0].Source == previewOSNavigationDestination,
    "PreviewOS lays out the active navigation destination");


static IEnumerable<PreviewOSLayoutNode> EnumeratePreviewOSNodes(PreviewOSLayoutNode node)
{
    yield return node;
    foreach (var child in node.Children)
        foreach (var nested in EnumeratePreviewOSNodes(child))
            yield return nested;
}

var previewOSTextSample = """
ZStack {
    LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)
        .ignoresSafeArea()
    VStack(spacing: 18) {
        Image(systemName: "sparkles")
            .font(.system(size: 42))
        Text("Hello, iPhone 17 Pro")
            .font(.title.bold())
        Text("SwiftUI Preview Studio")
            .foregroundStyle(.secondary)
        HStack {
            Image(systemName: "waveform")
            Text("Liquid Glass")
        }
        .padding()
        .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 22))
        Button("Get Started") { }
    }
    .padding()
}
""";
var previewOSTextRoot = new SwiftParser(previewOSTextSample).Parse();
var previewOSTextLayout = new PreviewOSLayoutEngine().Layout(
    previewOSTextRoot, PreviewOSDeviceProfile.IPhone17Pro);
var previewOSTextNodes = EnumeratePreviewOSNodes(previewOSTextLayout.Root).ToArray();
var previewOSTextViews = previewOSTextNodes.Where(item => item.Source.Type == "Text").ToArray();
Check(previewOSTextViews.Any(item => item.Source.Text == "Hello, iPhone 17 Pro"),
    "PreviewOS parser preserves the sample title text");
Check(previewOSTextViews.Any(item => item.Source.Text == "SwiftUI Preview Studio"),
    "PreviewOS parser preserves the sample subtitle text");
Check(previewOSTextViews.Any(item => item.Source.Text == "Liquid Glass"),
    "PreviewOS parser preserves glass-card text");
foreach (var item in previewOSTextViews)
    Console.WriteLine($"PREVIEWOS_TEXT_FRAME: '{item.Source.Text}' {item.Frame.X:0.0},{item.Frame.Y:0.0} {item.Frame.Width:0.0}x{item.Frame.Height:0.0}");
Check(previewOSTextViews.All(item => item.Frame.Width > 0 && item.Frame.Height > 0),
    "PreviewOS gives all visible text nodes non-zero layout frames");
Check(previewOSTextViews.All(item => item.Frame.Y >= 0 && item.Frame.Y < 874),
    "PreviewOS places text nodes inside the device logical screen");


var previewOSFullBleedStack = new UiNode { Type = "ZStack" };
var previewOSFullBleedGradient = new UiNode { Type = "LinearGradient", IgnoresSafeArea = true };
var previewOSSafeContent = new UiNode { Type = "Text", Text = "Safe content" };
previewOSFullBleedStack.Children.Add(previewOSFullBleedGradient);
previewOSFullBleedStack.Children.Add(previewOSSafeContent);
var previewOSFullBleedLayout = new PreviewOSLayoutEngine().Layout(
    previewOSFullBleedStack, PreviewOSDeviceProfile.IPhone17Pro);
var previewOSGradientLayout = previewOSFullBleedLayout.Root.Children[0];
Check(previewOSFullBleedLayout.SafeAreaFrame.Y == 62,
    "PreviewOS preserves the app's safe-area proposal while laying out full-bleed children");
Check(previewOSGradientLayout.Frame.X == 0 && previewOSGradientLayout.Frame.Y == 0 &&
      previewOSGradientLayout.Frame.Width == 402 && previewOSGradientLayout.Frame.Height == 874,
    "A nested ignoresSafeArea gradient expands to the full iPhone screen");
Check(previewOSFullBleedLayout.Root.Children[1].Frame.Y == 62,
    "Ordinary ZStack content remains inside the safe area");


// Preferences survive a PreviewOS runtime restart, without coupling smoke tests to user data.
var previewOSSettingsDirectory = Path.Combine(Path.GetTempPath(), "PreviewOS-Smoke-" + Guid.NewGuid().ToString("N"));
var previewOSSettingsPath = Path.Combine(previewOSSettingsDirectory, "settings.json");
try
{
    var persistentRuntime = new PreviewOSRuntime(PreviewOSDeviceProfile.IPhone17Pro, previewOSSettingsPath);
    persistentRuntime.LoadScene(previewOSRoot);
    persistentRuntime.Start();
    Check(persistentRuntime.ShowControlCenter(), "PreviewOS opens Control Center for preference persistence test");
    var tapTime = DateTimeOffset.UtcNow;
    Check(persistentRuntime.Input.PointerDown(91, 0.25 * 402, 0.14 * 874, 402, 874, tapTime),
        "Control Center preference tap begins");
    Check(persistentRuntime.Input.PointerUp(91, 0.25 * 402, 0.14 * 874, tapTime.AddMilliseconds(80)),
        "Control Center preference tap completes");
    Check(!persistentRuntime.WifiEnabled, "Wi-Fi preference changes through the shared input router");
    persistentRuntime.Input.PointerDown(92, 0.50 * 402, 0.39 * 874, 402, 874, tapTime.AddSeconds(1));
    persistentRuntime.Input.PointerUp(92, 0.50 * 402, 0.39 * 874, tapTime.AddSeconds(1).AddMilliseconds(80));
    var savedBrightness = persistentRuntime.Brightness;

    Check(persistentRuntime.ShowHomeScreen(), "PreviewOS returns to Home before saving its layout");
    Check(persistentRuntime.BeginHomeScreenEditing(0), "Home Screen edit mode starts on page one");
    Check(persistentRuntime.MoveHomeScreenApp(0, 1), "Home Screen app icons can be reordered on page one");
    Check(persistentRuntime.EndHomeScreenEditing(), "Home Screen edit mode ends after page-one reorder");
    Check(persistentRuntime.CurrentHomeScreenApps[0] == "Calendar",
        "Home Screen page-one reorder is reflected immediately");
    Check(persistentRuntime.ChangeHomeScreenPage(1), "PreviewOS changes to Home Screen page two");
    Check(persistentRuntime.BeginHomeScreenEditing(0), "Home Screen edit mode starts on page two");
    Check(persistentRuntime.MoveHomeScreenApp(0, 1), "Home Screen app icons can be reordered on page two");
    Check(persistentRuntime.EndHomeScreenEditing(), "Home Screen page-two edit mode ends");

    var restoredRuntime = new PreviewOSRuntime(PreviewOSDeviceProfile.IPhone17Pro, previewOSSettingsPath);
    Check(!restoredRuntime.WifiEnabled, "Wi-Fi setting restores from the local preferences file");
    Check(Math.Abs(restoredRuntime.Brightness - savedBrightness) < 0.001,
        "Brightness restores from the local preferences file");
    restoredRuntime.LoadScene(previewOSRoot);
    restoredRuntime.Start();
    Check(restoredRuntime.HomeScreenPage == 1,
        "Last active Home Screen page restores after a PreviewOS restart");
    Check(restoredRuntime.ShowHomeScreen(),
        "Restored PreviewOS returns to Home Screen before changing pages");
    Check(restoredRuntime.CurrentHomeScreenApps[0] == "Calculator" &&
          restoredRuntime.CurrentHomeScreenApps[1] == "Clock",
        "Page-two icon order restores after a PreviewOS restart");
    Check(restoredRuntime.ChangeHomeScreenPage(-1), "Restored Home Screen can navigate back to page one");
    Check(restoredRuntime.CurrentHomeScreenApps[0] == "Calendar" &&
          restoredRuntime.CurrentHomeScreenApps[1] == "Preview",
        "Page-one icon order also restores independently");
}
finally
{
    if (Directory.Exists(previewOSSettingsDirectory))
        Directory.Delete(previewOSSettingsDirectory, recursive: true);
}
