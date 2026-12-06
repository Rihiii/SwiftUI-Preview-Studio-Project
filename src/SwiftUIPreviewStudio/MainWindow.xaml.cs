using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SwiftUIPreviewStudio;

public partial class MainWindow : Window
{
    private bool _isUpdating;
    private UiNode? _currentRoot;
    private string? _projectRoot;
    private string? _currentFile;
    private int _selectedTab;\n    private int _glassDepth;
    private const string SampleCode = """
import SwiftUI

struct ContentView: View {
    var body: some View {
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
                    .buttonStyle(.borderedProminent)
            }
            .padding()
        }
    }
}
""";

    public MainWindow()
    {
        InitializeComponent();
        CodeEditor.Text = SampleCode;
        RefreshPreview();
    }

    private void CodeEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdating && IsLoaded)
            StatusText.Text = "変更あり — Previewで再描画できます";
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        try
        {
            _currentRoot = new SwiftParser(CodeEditor.Text).Parse();
            _selectedTab = 0;
            PreviewContent.Children.Clear();
            RenderNode(_currentRoot);
            StatusText.Text = "Preview updated · 独自SwiftUI構文エンジンで描画";
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException)
        {
            PreviewContent.Children.Clear();
            AddText("プレビューを生成できません", 17, FontWeights.Bold, "#B42318");
            AddText(ex.Message, 11, FontWeights.Normal, "#626873");
            StatusText.Text = "Parser: " + ex.Message;
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _isUpdating = true;
        CodeEditor.Text = SampleCode;
        _isUpdating = false;
        _currentFile = null;
        EditorFileName.Text = "ContentView.swift";
        RefreshPreview();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var root = _currentRoot ?? new SwiftParser(CodeEditor.Text).Parse();
            var path = ProjectZipExporter.Export(root);
            if (path is not null) StatusText.Text = $"ZIP exported: {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ZIP export error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Xcodeプロジェクトのフォルダーを選択" };
        if (dialog.ShowDialog() != true) return;
        _projectRoot = dialog.FolderName;
        ProjectTree.Items.Clear();
        var root = new TreeViewItem { Header = "▾  " + Path.GetFileName(_projectRoot), IsExpanded = true, Tag = _projectRoot };
        ProjectTree.Items.Add(root);
        AddDirectory(root, _projectRoot, 0);
        StatusText.Text = "Project opened: " + _projectRoot;
    }

    private static void AddDirectory(TreeViewItem parent, string path, int depth)
    {
        if (depth > 5) return;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(x => x))
            {
                var item = new TreeViewItem { Header = "▸  " + Path.GetFileName(dir), Tag = dir };
                parent.Items.Add(item);
                item.Expanded += (_, _) =>
                {
                    if (item.Items.Count == 1 && item.Items[0] is string)
                    {
                        item.Items.Clear();
                        AddDirectory(item, dir, depth + 1);
                    }
                };
                item.Items.Add("Loading");
            }
            foreach (var file in Directory.EnumerateFiles(path).Where(x => Path.GetExtension(x).Equals(".swift", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x))
                parent.Items.Add(new TreeViewItem { Header = "swift  " + Path.GetFileName(file), Tag = file });
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private void ProjectTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (ProjectTree.SelectedItem is not TreeViewItem item || item.Tag is not string path || !File.Exists(path)) return;
        if (!Path.GetExtension(path).Equals(".swift", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            CodeEditor.Text = File.ReadAllText(path);
            _currentFile = path;
            EditorFileName.Text = Path.GetFileName(path);
            RefreshPreview();
        }
        catch (Exception ex) { StatusText.Text = "ファイルを開けません: " + ex.Message; }
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Swift files (*.swift)|*.swift|All files (*.*)|*.*", Title = "Swiftファイルを開く" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            CodeEditor.Text = File.ReadAllText(dialog.FileName);
            _currentFile = dialog.FileName;
            EditorFileName.Text = Path.GetFileName(_currentFile);
            StatusText.Text = "Opened: " + _currentFile;
        }
        catch (Exception ex) { StatusText.Text = "Open failed: " + ex.Message; }
    }

    private void SaveFile_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentFile))
        {
            var dialog = new SaveFileDialog { Filter = "Swift files (*.swift)|*.swift", FileName = "ContentView.swift" };
            if (dialog.ShowDialog() != true) return;
            _currentFile = dialog.FileName;
        }
        try
        {
            File.WriteAllText(_currentFile, CodeEditor.Text);
            StatusText.Text = "Saved: " + _currentFile;
        }
        catch (Exception ex) { StatusText.Text = "Save failed: " + ex.Message; }
    }

    private void RenderNode(UiNode root)
    {
        if (root.IsTabView)
        {
            if (root.Children.Count == 0) return;
            var selected = root.Children[Math.Clamp(_selectedTab, 0, root.Children.Count - 1)];
            RenderChildren(selected);
        }
        else RenderChildren(root);
    }

    private void RenderChildren(UiNode node)
    {
        if (node.Type is "VStack" or "ZStack" or "ScrollView" or "NavigationStack" or "List" or "Form")
        {
            foreach (var child in node.Children) RenderElement(child, PreviewContent);
        }
        else RenderElement(node, PreviewContent);
    }

    private void RenderElement(UiNode node, Panel parent)
    {
        switch (node.Type)
        {
            case "Text":
                AddText(node.Text, node.FontSize ?? 16, FontWeights.Regular, node.ForegroundColor ?? "#17191D", parent);
                break;
            case "Button":
                var button = new Button
                {
                    Content = node.Text, Padding = new Thickness(18, 11, 18, 11),
                    Margin = new Thickness(0, 5, 0, 9), HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush("#087AFF"), Foreground = Brushes.White, BorderThickness = new Thickness(0),
                    FontSize = 14, Cursor = System.Windows.Input.Cursors.Hand
                };
                button.Click += (_, _) => StatusText.Text = $"「{node.Text}」がタップされました";
                parent.Children.Add(button);
                break;
            case "Image":
                AddText(node.SystemImage.Length > 0 ? Glyph(node.SystemImage) : "▧ " + node.Text, 32, FontWeights.Medium, "#3978D6", parent);
                break;
            case "Spacer":
                parent.Children.Add(new Border { Height = 20 });
                break;
            case "Divider":
                parent.Children.Add(new Border { Height = 1, Background = Brush("#D7D9DE"), Margin = new Thickness(0, 8, 0, 12) });
                break;
            case "VStack":
            case "HStack":
            case "ZStack":
            case "ScrollView":
            case "NavigationStack":
            case "List":
            case "Form":
            case "Section":
                var stack = new StackPanel
                {
                    Orientation = node.Type == "HStack" ? Orientation.Horizontal : Orientation.Vertical,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                parent.Children.Add(stack);
                foreach (var child in node.Children) RenderElement(child, stack);
                break;
            case "RoundedRectangle":
            case "Rectangle":
            case "Circle":
                var shape = new Border
                {
                    Height = node.Height ?? 76, MinWidth = 40,
                    CornerRadius = new CornerRadius(node.Type == "Circle" ? 100 : node.CornerRadius ?? 18),
                    Background = Brush(node.BackgroundColor ?? "#DDE7F8"),
                    Margin = new Thickness(0, 5, 0, 10)
                };
                parent.Children.Add(shape);
                break;
            case "Toggle":
            case "TextField":
            case "Slider":
            case "ProgressView":
                var control = node.Type switch
                {
                    "Toggle" => (FrameworkElement)new CheckBox { Content = node.Text, IsChecked = true, Margin = new Thickness(0, 5, 0, 10), Foreground = Brush("#17191D") },
                    "TextField" => new TextBox { Text = node.Text, Padding = new Thickness(10), Margin = new Thickness(0, 5, 0, 10), Background = Brushes.White, Foreground = Brush("#17191D") },
                    "Slider" => new Slider { Minimum = 0, Maximum = 100, Value = 45, Margin = new Thickness(0, 8, 0, 12) },
                    _ => new ProgressBar { Minimum = 0, Maximum = 100, Value = 65, Height = 5, Margin = new Thickness(0, 8, 0, 12) }
                };
                parent.Children.Add(control);
                break;
            case "Label":
                AddText(Glyph(node.SystemImage) + "  " + node.Text, 15, FontWeights.Medium, "#252A32", parent);
                break;
            default:
                if (node.Children.Count > 0)
                    foreach (var child in node.Children) RenderElement(child, parent);
                else if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 14, FontWeights.Regular, "#252A32", parent);
                break;
        }

        if (node.IsGlass && parent.Children.Count > 0)
            ApplyGlassTreatment(parent.Children[^1] as FrameworkElement);
    }

    private static void ApplyGlassTreatment(FrameworkElement? element)
    {
        if (element is null) return;
        element.Opacity = 0.96;
        element.Effect = new DropShadowEffect { Color = Color.FromArgb(65, 40, 55, 90), BlurRadius = 18, ShadowDepth = 5, Opacity = 0.45 };
        if (element is Border border)
        {
            border.Background = new LinearGradientBrush(
                new GradientStopCollection {
                    new(Color.FromArgb(205, 255, 255, 255), 0),
                    new(Color.FromArgb(125, 232, 241, 255), 0.42),
                    new(Color.FromArgb(175, 255, 255, 255), 1)
                }, 35);
            border.BorderBrush = new LinearGradientBrush(
                new GradientStopCollection {
                    new(Color.FromArgb(235, 255, 255, 255), 0),
                    new(Color.FromArgb(90, 130, 150, 190), 0.55),
                    new(Color.FromArgb(190, 255, 255, 255), 1)
                }, 45);
            border.BorderThickness = new Thickness(1);
        }
    }

    private void AddText(string value, double size, FontWeight weight, string color, Panel? parent = null)
    {
        (parent ?? PreviewContent).Children.Add(new TextBlock
        {
            Text = value, FontSize = size, FontWeight = weight, Foreground = _glassDepth > 0 ? new LinearGradientBrush(new GradientStopCollection { new(Color.FromArgb(255, 255, 255, 255), 0), new(Color.FromArgb(255, 100, 119, 151), 0.48), new(Color.FromArgb(255, 255, 255, 255), 0.72), new(Color.FromArgb(255, 45, 55, 72), 1) }, 90) : Brush(color),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 9),
            Effect = new DropShadowEffect { Color = Color.FromArgb(45, 255, 255, 255), BlurRadius = 1, ShadowDepth = 0, Opacity = 0.7 }
        });
    }

    private static SolidColorBrush Brush(string value) => (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;
    private static string Glyph(string name) => name switch
    {
        "house" or "house.fill" => "⌂", "gear" or "gearshape" => "⚙", "sparkles" => "✦",
        "heart" or "heart.fill" => "♥", "person" or "person.fill" => "●", "star" or "star.fill" => "★",
        "waveform" => "≋", "bell" => "♢", "magnifyingglass" => "⌕", "chevron.right" => "›",
        "calendar" => "▦", "chart.bar" => "▥", "book" => "▤", "bolt" => "ϟ", "cloud" => "☁", _ => "✧"
    };
}