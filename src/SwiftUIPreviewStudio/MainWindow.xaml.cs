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
    private string? _currentFile;
    private int _selectedTab;
    private int _glassDepth;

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
            PreviewTabBar.Children.Clear();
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

        ProjectTree.Items.Clear();
        var root = new TreeViewItem
        {
            Header = "▾  " + Path.GetFileName(dialog.FolderName),
            IsExpanded = true,
            Tag = dialog.FolderName
        };
        ProjectTree.Items.Add(root);
        AddDirectory(root, dialog.FolderName, 0);
        StatusText.Text = "Project opened: " + dialog.FolderName;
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
                item.Items.Add("Loading");
                item.Expanded += (_, _) =>
                {
                    if (item.Items.Count == 1 && item.Items[0] is string)
                    {
                        item.Items.Clear();
                        AddDirectory(item, dir, depth + 1);
                    }
                };
            }

            foreach (var file in Directory.EnumerateFiles(path)
                         .Where(x => Path.GetExtension(x).Equals(".swift", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(x => x))
            {
                parent.Items.Add(new TreeViewItem
                {
                    Header = "swift  " + Path.GetFileName(file),
                    Tag = file
                });
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private void ProjectTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (ProjectTree.SelectedItem is not TreeViewItem item || item.Tag is not string path) return;

        if (path == "sample")
        {
            CodeEditor.Text = SampleCode;
            _currentFile = null;
            EditorFileName.Text = item.Header?.ToString() ?? "ContentView.swift";
            RefreshPreview();
            return;
        }

        if (!File.Exists(path) || !Path.GetExtension(path).Equals(".swift", StringComparison.OrdinalIgnoreCase))
            return;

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
        var dialog = new OpenFileDialog
        {
            Filter = "Swift files (*.swift)|*.swift|All files (*.*)|*.*",
            Title = "Swiftファイルを開く"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            CodeEditor.Text = File.ReadAllText(dialog.FileName);
            _currentFile = dialog.FileName;
            EditorFileName.Text = Path.GetFileName(_currentFile);
            StatusText.Text = "Opened: " + _currentFile;
            RefreshPreview();
        }
        catch (Exception ex) { StatusText.Text = "Open failed: " + ex.Message; }
    }

    private void SaveFile_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentFile))
        {
            var dialog = new SaveFileDialog
            {
                Filter = "Swift files (*.swift)|*.swift",
                FileName = "ContentView.swift"
            };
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
        PreviewTabBar.Children.Clear();

        if (!root.IsTabView)
        {
            RenderChildren(root);
            return;
        }

        if (root.Children.Count == 0) return;

        for (int i = 0; i < root.Children.Count; i++)
        {
            int index = i;
            var tab = root.Children[i];
            PreviewTabBar.Children.Add(CreateTabButton(
                Glyph(tab.IconName),
                string.IsNullOrWhiteSpace(tab.TabTitle) ? $"Tab {i + 1}" : tab.TabTitle,
                i == _selectedTab,
                () =>
                {
                    _selectedTab = index;
                    PreviewContent.Children.Clear();
                    RenderNode(root);
                }));
        }

        RenderChildren(root.Children[Math.Clamp(_selectedTab, 0, root.Children.Count - 1)]);
    }

    private static Button CreateTabButton(string icon, string title, bool selected, Action onClick)
    {
        var content = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        content.Children.Add(new TextBlock
        {
            Text = icon, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = selected ? Brush("#087AFF") : Brush("#858B96")
        });
        content.Children.Add(new TextBlock
        {
            Text = title, FontSize = 9, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = selected ? Brush("#087AFF") : Brush("#858B96")
        });

        var button = new Button
        {
            Content = content,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 2, 4, 2)
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private void RenderChildren(UiNode node)
    {
        if (node.Type is "VStack" or "ZStack" or "ScrollView" or "NavigationStack" or "List" or "Form" or "Section")
        {
            foreach (var child in node.Children) RenderElement(child, PreviewContent);
        }
        else
        {
            RenderElement(node, PreviewContent);
        }
    }

    private void RenderElement(UiNode node, Panel parent)
    {
        if (node.IsGlass)
        {
            var glass = new Border
            {
                CornerRadius = new CornerRadius(node.CornerRadius ?? 22),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 5, 0, 12),
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(218, 255, 255, 255), 0),
                    new(Color.FromArgb(148, 226, 238, 255), 0.48),
                    new(Color.FromArgb(188, 255, 255, 255), 1)
                }, 35),
                BorderBrush = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(245, 255, 255, 255), 0),
                    new(Color.FromArgb(105, 126, 150, 190), 0.52),
                    new(Color.FromArgb(215, 255, 255, 255), 1)
                }, 45),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    Color = Color.FromArgb(75, 35, 52, 85),
                    BlurRadius = 18,
                    ShadowDepth = 5,
                    Opacity = 0.45
                }
            };

            parent.Children.Add(glass);
            var inner = new StackPanel();
            glass.Child = inner;
            node.IsGlass = false;
            _glassDepth++;
            RenderElementCore(node, inner);
            _glassDepth--;
            node.IsGlass = true;
            return;
        }

        RenderElementCore(node, parent);
    }

    private void RenderElementCore(UiNode node, Panel parent)
    {
        switch (node.Type)
        {
            case "Text":
                AddText(node.Text, node.FontSize ?? 16, FontWeights.Regular,
                    node.ForegroundColor ?? "#17191D", parent);
                break;

            case "Button":
                var button = new Button
                {
                    Content = node.Text,
                    Padding = new Thickness(18, 11, 18, 11),
                    Margin = new Thickness(0, 5, 0, 9),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush("#087AFF"),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontSize = 14,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                button.Click += (_, _) => StatusText.Text = $"「{node.Text}」がタップされました";
                parent.Children.Add(button);
                break;

            case "Image":
                AddText(node.SystemImage.Length > 0 ? Glyph(node.SystemImage) : "▧ " + node.Text,
                    32, FontWeights.Medium, "#3978D6", parent);
                break;

            case "Spacer":
                parent.Children.Add(new Border { Height = 20 });
                break;

            case "Divider":
                parent.Children.Add(new Border
                {
                    Height = 1, Background = Brush("#D7D9DE"),
                    Margin = new Thickness(0, 8, 0, 12)
                });
                break;

            case "ZStack":
                var overlay = new Grid();
                parent.Children.Add(overlay);
                foreach (var child in node.Children) RenderElement(child, overlay);
                break;

            case "VStack": case "HStack":
            case "ScrollView": case "NavigationStack": case "NavigationSplitView":
            case "List": case "Form": case "Section": case "Group":
            case "LazyVStack": case "LazyHStack":
                var stack = new StackPanel
                {
                    Orientation = node.Type is "HStack" or "LazyHStack"
                        ? Orientation.Horizontal : Orientation.Vertical,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                parent.Children.Add(stack);
                foreach (var child in node.Children) RenderElement(child, stack);
                break;

            case "LinearGradient": case "RadialGradient": case "AngularGradient":
                parent.Children.Add(new Border
                {
                    Height = 540,
                    Background = new LinearGradientBrush(new GradientStopCollection
                    {
                        new(Color.FromRgb(90, 78, 190), 0),
                        new(Color.FromRgb(35, 49, 105), 0.48),
                        new(Color.FromRgb(8, 12, 28), 1)
                    }, 90)
                });
                break;

            case "Color":
                parent.Children.Add(new Border { Height = 540, Background = Brush("#2874C8") });
                break;

            case "AsyncImage":
                AddText("▧  " + (node.Text.Length > 0 ? node.Text : "Image preview"), 14, FontWeights.Medium, "#667085", parent);
                break;

            case "DatePicker":
                parent.Children.Add(new DatePicker { Margin = new Thickness(0, 5, 0, 10) });
                break;

            case "Stepper":
                parent.Children.Add(new TextBox { Text = "0   −   +", Padding = new Thickness(10), Margin = new Thickness(0, 5, 0, 10) });
                break;

            case "TextEditor":
                parent.Children.Add(new TextBox { Text = node.Text, AcceptsReturn = true, MinHeight = 90, Padding = new Thickness(10), Margin = new Thickness(0, 5, 0, 10), Background = Brushes.White, Foreground = Brush("#17191D") });
                break;

            case "NavigationLink": case "Menu":
                var navButton = new Button { Content = node.Text.Length > 0 ? node.Text : "Open", Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 4, 0, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
                parent.Children.Add(navButton);
                break;

            case "RoundedRectangle": case "Rectangle": case "Circle": case "Capsule":
                parent.Children.Add(new Border
                {
                    Height = node.Height ?? 76,
                    MinWidth = 40,
                    CornerRadius = new CornerRadius(node.Type is "Circle" or "Capsule"
                        ? 100 : node.CornerRadius ?? 18),
                    Background = Brush(node.BackgroundColor ?? "#DDE7F8"),
                    Margin = new Thickness(0, 5, 0, 10)
                });
                break;

            case "Toggle": case "TextField": case "SecureField":
            case "Slider": case "ProgressView":
                FrameworkElement control = node.Type switch
                {
                    "Toggle" => new CheckBox
                    {
                        Content = node.Text, IsChecked = true,
                        Margin = new Thickness(0, 5, 0, 10), Foreground = Brush("#17191D")
                    },
                    "TextField" => new TextBox
                    {
                        Text = node.Text, Padding = new Thickness(10),
                        Margin = new Thickness(0, 5, 0, 10),
                        Background = Brushes.White, Foreground = Brush("#17191D")
                    },
                    "SecureField" => new PasswordBox
                    {
                        Padding = new Thickness(10), Margin = new Thickness(0, 5, 0, 10)
                    },
                    "Slider" => new Slider
                    {
                        Minimum = 0, Maximum = 100, Value = 45,
                        Margin = new Thickness(0, 8, 0, 12)
                    },
                    _ => new ProgressBar
                    {
                        Minimum = 0, Maximum = 100, Value = 65,
                        Height = 5, Margin = new Thickness(0, 8, 0, 12)
                    }
                };
                parent.Children.Add(control);
                break;

            case "Label":
                AddText(Glyph(node.SystemImage) + "  " + node.Text,
                    15, FontWeights.Medium, "#252A32", parent);
                break;

            default:
                if (node.Children.Count > 0)
                    foreach (var child in node.Children) RenderElement(child, parent);
                else if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 14, FontWeights.Regular, "#252A32", parent);
                break;
        }
    }

    private void AddText(string value, double size, FontWeight weight, string color, Panel? parent = null)
    {
        Brush foreground = _glassDepth > 0
            ? new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(255, 255, 255, 255), 0),
                new(Color.FromArgb(255, 100, 119, 151), 0.48),
                new(Color.FromArgb(255, 255, 255, 255), 0.72),
                new(Color.FromArgb(255, 45, 55, 72), 1)
            }, 90)
            : Brush(color);

        (parent ?? PreviewContent).Children.Add(new TextBlock
        {
            Text = value,
            FontSize = size,
            FontWeight = weight,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 9),
            Effect = new DropShadowEffect
            {
                Color = Color.FromArgb(45, 255, 255, 255),
                BlurRadius = 1,
                ShadowDepth = 0,
                Opacity = 0.7
            }
        });
    }

    private static SolidColorBrush Brush(string value)
        => (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;

    private static string Glyph(string name) => name switch
    {
        "house" or "house.fill" => "⌂",
        "gear" or "gearshape" => "⚙",
        "sparkles" => "✦",
        "heart" or "heart.fill" => "♥",
        "person" or "person.fill" => "●",
        "star" or "star.fill" => "★",
        "waveform" => "≋",
        "bell" => "♢",
        "magnifyingglass" => "⌕",
        "chevron.right" => "›",
        "calendar" => "▦",
        "chart.bar" => "▥",
        "book" => "▤",
        "bolt" => "ϟ",
        "cloud" => "☁",
        _ => "✧"
    };
}