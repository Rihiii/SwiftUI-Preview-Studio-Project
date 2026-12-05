using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SwiftUIPreviewStudio;

public partial class MainWindow : Window
{
    private bool _isUpdating;
    private UiNode? _currentRoot;
    private int _selectedTab;

    private const string SampleCode = """
TabView {
    VStack {
        Text("ようこそ")
        Text("SwiftUI Preview Studio")
        Button("タップしてください") {
            // Preview action
        }
        Spacer()
    }
    .tabItem {
        Label("ホーム", systemImage: "house")
    }

    VStack {
        Text("設定")
        Text("ここに設定項目が表示されます")
    }
    .tabItem {
        Label("設定", systemImage: "gear")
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
            StatusText.Text = "コードが変更されました — プレビュー更新を押してください";
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        try
        {
            _currentRoot = new SwiftParser(CodeEditor.Text).Parse();
            _selectedTab = 0;
            RenderNode(_currentRoot);
            StatusText.Text = "プレビューを更新しました — 対応構文を解析して描画しています";
        }
        catch (FormatException ex)
        {
            StatusText.Text = "構文エラー: " + ex.Message;
            PreviewContent.Children.Clear();
            PreviewTabBar.Children.Clear();
            AddPreviewText("プレビューを生成できません", 16, FontWeights.Bold, "#B42318");
            AddPreviewText(ex.Message, 11, FontWeights.Normal, "#626873");
        }
        catch (Exception ex)
        {
            StatusText.Text = "描画エラー: " + ex.Message;
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _isUpdating = true;
        CodeEditor.Text = SampleCode;
        _isUpdating = false;
        RefreshPreview();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var root = _currentRoot ?? new SwiftParser(CodeEditor.Text).Parse();
            var path = ProjectZipExporter.Export(root);
            if (path is not null)
                StatusText.Text = $"ZIPを書き出しました: {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ZIP出力エラー", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RenderNode(UiNode root)
    {
        PreviewContent.Children.Clear();
        PreviewTabBar.Children.Clear();
        if (root.IsTabView)
        {
            for (int i = 0; i < root.Children.Count; i++)
            {
                int tabIndex = i;
                var tab = root.Children[i];
                PreviewTabBar.Children.Add(CreateTabButton(
                    IconGlyph(tab.IconName), string.IsNullOrWhiteSpace(tab.TabTitle) ? $"タブ{i + 1}" : tab.TabTitle,
                    i == _selectedTab, () => { _selectedTab = tabIndex; RenderNode(root); }));
            }
            RenderChildren(root.Children[Math.Clamp(_selectedTab, 0, root.Children.Count - 1)]);
        }
        else
        {
            RenderChildren(root);
        }
    }

    private void RenderChildren(UiNode node)
    {
        if (node.Type is "VStack" or "TabView")
        {
            foreach (var child in node.Children) RenderElement(child, PreviewContent, false);
        }
        else RenderElement(node, PreviewContent, false);
    }

    private void RenderElement(UiNode node, Panel parent, bool horizontal)
    {
        switch (node.Type)
        {
            case "Text":
                parent.Children.Add(new TextBlock
                {
                    Text = node.Text, FontSize = 15, Foreground = Brush("#15171B"),
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
                });
                break;
            case "Button":
                var button = new Button
                {
                    Content = node.Text, Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(0, 2, 0, 10), HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush("#1678F2"), Foreground = Brushes.White,
                    BorderThickness = new Thickness(0), FontSize = 13
                };
                button.Click += (_, _) => StatusText.Text = $"「{node.Text}」がタップされました（プレビュー）";
                parent.Children.Add(button);
                break;
            case "Spacer":
                parent.Children.Add(new Border { Height = 18 });
                break;
            case "VStack":
            case "HStack":
                var stack = new StackPanel
                {
                    Orientation = node.Type == "HStack" ? Orientation.Horizontal : Orientation.Vertical,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                parent.Children.Add(stack);
                foreach (var child in node.Children) RenderElement(child, stack, node.Type == "HStack");
                break;
            case "Label":
                parent.Children.Add(new TextBlock { Text = $"{IconGlyph(node.IconName)}  {node.Text}", Foreground = Brush("#15171B") });
                break;
        }
    }

    private void AddPreviewText(string value, double size, FontWeight weight, string color)
    {
        PreviewContent.Children.Add(new TextBlock
        {
            Text = value, FontSize = size, FontWeight = weight, Foreground = Brush(color),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        });
    }

    private Button CreateTabButton(string icon, string title, bool selected, Action onClick)
    {
        var button = new Button
        {
            Content = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = icon, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, Foreground = selected ? Brushes.DodgerBlue : Brushes.Gray },
                    new TextBlock { Text = title, FontSize = 9, HorizontalAlignment = HorizontalAlignment.Center, Foreground = selected ? Brushes.DodgerBlue : Brushes.Gray }
                }
            },
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 2, 4, 2)
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static SolidColorBrush Brush(string value) =>
        (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;

    private static string IconGlyph(string name) => name switch
    {
        "house" or "house.fill" => "⌂",
        "gear" or "gearshape" => "⚙",
        "person" or "person.fill" => "●",
        "book" or "book.fill" => "▤",
        "magnifyingglass" => "⌕",
        _ => "●"
    };
}