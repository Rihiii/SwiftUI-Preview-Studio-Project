using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SwiftUIPreviewStudio;

public partial class MainWindow : Window
{
    private bool _isUpdating;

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
        RenderPlaceholder();
    }

    private void CodeEditor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdating && IsLoaded)
            StatusText.Text = "コードが変更されました — プレビュー更新を押してください";
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RenderPlaceholder();
        StatusText.Text = "プレビュー枠を更新しました — 構文解析エンジンは次の開発段階で実装します";
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _isUpdating = true;
        CodeEditor.Text = SampleCode;
        _isUpdating = false;
        RenderPlaceholder();
        StatusText.Text = "サンプルコードにリセットしました";
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("ZIP出力機能は次の開発段階で実装します。", "SwiftUI Preview Studio",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RenderPlaceholder()
    {
        PreviewContent.Children.Clear();
        PreviewTabBar.Children.Clear();
        AddPreviewText("ようこそ", 25, FontWeights.Bold, "#15171B");
        AddPreviewText("SwiftUI Preview Studio", 13, FontWeights.Normal, "#626873");
        PreviewContent.Children.Add(new Border { Height = 24 });

        var button = new Button
        {
            Content = "タップしてください",
            Padding = new Thickness(16, 11, 16, 11),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromRgb(0x16, 0x78, 0xF2)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontSize = 13
        };
        button.Click += (_, _) => StatusText.Text = "プレビュー内のボタンがクリックされました";
        PreviewContent.Children.Add(button);

        PreviewTabBar.Children.Add(CreateTabButton("⌂", "ホーム", true));
        PreviewTabBar.Children.Add(CreateTabButton("⚙", "設定", false));
    }

    private void AddPreviewText(string value, double size, FontWeight weight, string color)
    {
        PreviewContent.Children.Add(new TextBlock
        {
            Text = value, FontSize = size, FontWeight = weight,
            Foreground = (Brush)new BrushConverter().ConvertFromString(color)!,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        });
    }

    private Button CreateTabButton(string icon, string title, bool selected)
    {
        return new Button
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
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 2, 4, 2)
        };
    }
}
