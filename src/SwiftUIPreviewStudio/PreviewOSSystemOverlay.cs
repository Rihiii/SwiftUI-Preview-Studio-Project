using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SwiftUIPreviewStudio;

/// <summary>
/// WPF host adapter for PreviewOS system surfaces. App content remains rendered
/// by PreviewOSSurface; this layer owns only the OS shell and system overlays.
/// </summary>
public sealed class PreviewOSSystemOverlay : Grid
{
    private PreviewOSSystemCompositor? _compositor;
    private bool _updating;

    public PreviewOSSystemOverlay()
    {
        Background = Brushes.Transparent;
        ClipToBounds = true;
        Visibility = Visibility.Collapsed;
        IsHitTestVisible = false;
    }

    internal void Bind(PreviewOSSystemCompositor compositor)
    {
        if (_compositor is not null) _compositor.StateChanged -= OnStateChanged;
        _compositor = compositor ?? throw new ArgumentNullException(nameof(compositor));
        _compositor.StateChanged += OnStateChanged;
        RenderSurface(_compositor.Snapshot());
    }

    private void OnStateChanged(PreviewOSSystemSnapshot snapshot)
    {
        if (Dispatcher.CheckAccess()) RenderSurface(snapshot);
        else Dispatcher.BeginInvoke(new Action(() => RenderSurface(snapshot)));
    }

    private void RenderSurface(PreviewOSSystemSnapshot snapshot)
    {
        _updating = true;
        Children.Clear();
        var isApp = snapshot.Surface == PreviewOSSystemSurface.AppPreview;
        Visibility = isApp ? Visibility.Collapsed : Visibility.Visible;
        IsHitTestVisible = !isApp;
        if (isApp)
        {
            _updating = false;
            return;
        }

        UIElement surface = snapshot.Surface switch
        {
            PreviewOSSystemSurface.HomeScreen => BuildHome(snapshot),
            PreviewOSSystemSurface.LockScreen => BuildLockScreen(snapshot),
            PreviewOSSystemSurface.NotificationCenter => BuildNotifications(snapshot),
            PreviewOSSystemSurface.ControlCenter => BuildControlCenter(snapshot),
            PreviewOSSystemSurface.AppSwitcher => BuildAppSwitcher(snapshot),
            PreviewOSSystemSurface.SystemApp => BuildSystemApp(snapshot),
            _ => new Grid()
        };

        Children.Add(surface);
        _updating = false;
    }

    private UIElement BuildHome(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = WallpaperBrush() };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var content = new StackPanel { Margin = new Thickness(24, 65, 24, 30) };
        content.Children.Add(new TextBlock
        {
            Text = snapshot.TimeText,
            FontSize = 58,
            FontWeight = FontWeights.Light,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        content.Children.Add(new TextBlock
        {
            Text = snapshot.DateText,
            FontSize = 15,
            Foreground = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 36)
        });

        var icons = new UniformGrid { Columns = 3, Rows = 2, Margin = new Thickness(0, 0, 0, 26) };
        AddAppIcon(icons, "Preview Studio", "◈", "#0A84FF", () => _compositor?.ReturnToPreviewApp());
        AddAppIcon(icons, "Settings", "⚙", "#737B89", () => _compositor?.LaunchSystemApp("Settings"));
        AddAppIcon(icons, "Photos", "✿", "#E7A64B", () => _compositor?.LaunchSystemApp("Photos"));
        AddAppIcon(icons, "Calendar", "▦", "#E85B58", () => _compositor?.LaunchSystemApp("Calendar"));
        AddAppIcon(icons, "Notes", "▤", "#E0C34D", () => _compositor?.LaunchSystemApp("Notes"));
        AddAppIcon(icons, "Weather", "☀", "#4EA9DE", () => _compositor?.LaunchSystemApp("Weather"));
        content.Children.Add(icons);
        Grid.SetRow(content, 0);
        root.Children.Add(content);

        var dock = new Border
        {
            Margin = new Thickness(18, 8, 18, 34),
            Padding = new Thickness(10),
            CornerRadius = new CornerRadius(25),
            Background = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        var dockIcons = new UniformGrid { Columns = 4 };
        AddDockIcon(dockIcons, "☎", "Phone");
        AddDockIcon(dockIcons, "✉", "Mail");
        AddDockIcon(dockIcons, "◎", "Safari");
        AddDockIcon(dockIcons, "♫", "Music");
        dock.Child = dockIcons;
        Grid.SetRow(dock, 1);
        root.Children.Add(dock);
        return root;
    }

    private UIElement BuildLockScreen(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = WallpaperBrush() };
        var panel = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(20, 70, 20, 30)
        };
        panel.Children.Add(new TextBlock
        {
            Text = snapshot.TimeText,
            FontSize = 76,
            FontWeight = FontWeights.Light,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        panel.Children.Add(new TextBlock
        {
            Text = snapshot.DateText,
            FontSize = 17,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 40)
        });
        panel.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(20),
            Child = new TextBlock
            {
                Text = "PreviewOS\nプレビュー端末はロックされています。",
                Foreground = Brushes.White,
                FontSize = 14,
                TextAlignment = TextAlignment.Center
            }
        });
        var unlock = ActionButton("上にスワイプ、またはタップしてロック解除", () => _compositor?.Unlock());
        unlock.Margin = new Thickness(12, 54, 12, 20);
        panel.Children.Add(unlock);
        root.Children.Add(panel);
        return root;
    }

    private UIElement BuildNotifications(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = new SolidColorBrush(Color.FromArgb(245, 24, 30, 43)) };
        var panel = new StackPanel { Margin = new Thickness(22, 76, 22, 30) };
        panel.Children.Add(Title("通知センター", snapshot.TimeText));
        panel.Children.Add(GlassCard("通知", "SwiftUI Preview Studio\nプレビューランタイムは正常に動作しています。"));
        panel.Children.Add(GlassCard("PreviewOS", "ここにアプリとシステムの通知が表示されます。"));
        panel.Children.Add(ActionButton("閉じる", () => _compositor?.DismissSystemOverlay()));
        root.Children.Add(panel);
        return root;
    }

    private UIElement BuildControlCenter(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = new SolidColorBrush(Color.FromArgb(238, 27, 34, 49)) };
        var panel = new StackPanel { Margin = new Thickness(18, 75, 18, 38) };
        panel.Children.Add(Title("コントロールセンター", snapshot.TimeText));
        var tiles = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 12) };
        tiles.Children.Add(SystemTile("Wi-Fi", snapshot.WifiEnabled, () => _compositor?.ToggleWifi()));
        tiles.Children.Add(SystemTile("Bluetooth", snapshot.BluetoothEnabled, () => _compositor?.ToggleBluetooth()));
        tiles.Children.Add(SystemTile("機内モード", snapshot.AirplaneModeEnabled, () => _compositor?.ToggleAirplaneMode()));
        tiles.Children.Add(SystemTile("集中モード", snapshot.FocusEnabled, () => _compositor?.ToggleFocus()));
        tiles.Children.Add(SystemTile("フラッシュライト", snapshot.FlashlightEnabled, () => _compositor?.ToggleFlashlight()));
        tiles.Children.Add(SystemTile($"バッテリー {snapshot.BatteryPercent}%", snapshot.BatteryPercent > 15, () => _compositor?.SetBatteryPercent(snapshot.BatteryPercent > 15 ? 15 : 86)));
        panel.Children.Add(tiles);
        panel.Children.Add(Title("画面の明るさ", $"{snapshot.Brightness:P0}"));
        var brightness = new Slider { Minimum = 0.05, Maximum = 1, Value = snapshot.Brightness, Margin = new Thickness(2, 0, 2, 10) };
        brightness.PreviewMouseLeftButtonUp += (_, _) => _compositor?.SetBrightness(brightness.Value);
        brightness.KeyUp += (_, _) => _compositor?.SetBrightness(brightness.Value);
        panel.Children.Add(brightness);
        panel.Children.Add(Title("音量", $"{snapshot.Volume:P0}"));
        var volume = new Slider { Minimum = 0, Maximum = 1, Value = snapshot.Volume, Margin = new Thickness(2, 0, 2, 18) };
        volume.PreviewMouseLeftButtonUp += (_, _) => _compositor?.SetVolume(volume.Value);
        volume.KeyUp += (_, _) => _compositor?.SetVolume(volume.Value);
        panel.Children.Add(volume);
        panel.Children.Add(ActionButton("閉じる", () => _compositor?.DismissSystemOverlay()));
        root.Children.Add(panel);
        return root;
    }

    private UIElement BuildAppSwitcher(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = new SolidColorBrush(Color.FromArgb(238, 13, 16, 23)) };
        var panel = new StackPanel
        {
            Margin = new Thickness(24, 85, 24, 50),
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(Title("App Switcher", "実行中のプレビュー"));
        panel.Children.Add(new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(30),
            Padding = new Thickness(18),
            Margin = new Thickness(8, 20, 8, 22),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "◈  Preview Studio", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = Brush("#20242C") },
                    new Border { Height = 360, Background = Brush("#F4F6FA"), CornerRadius = new CornerRadius(18), Margin = new Thickness(0, 14, 0, 0),
                        Child = new TextBlock { Text = "SwiftUI App Preview", FontSize = 18, Foreground = Brush("#303846"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }
                }
            }
        });
        panel.Children.Add(ActionButton("プレビューに戻る", () => _compositor?.ReturnToPreviewApp()));
        root.Children.Add(panel);
        return root;
    }

    private UIElement BuildSystemApp(PreviewOSSystemSnapshot snapshot)
    {
        var root = new Grid { Background = Brush("#F3F4F7") };
        var panel = new StackPanel { Margin = new Thickness(22, 78, 22, 30) };
        panel.Children.Add(new TextBlock
        {
            Text = snapshot.ActiveAppName,
            FontSize = 32,
            FontWeight = FontWeights.Bold,
            Foreground = Brush("#17191D"),
            Margin = new Thickness(0, 0, 0, 22)
        });
        panel.Children.Add(GlassCard("PreviewOS", $"{snapshot.ActiveAppName} のプレビュー画面です。"));
        panel.Children.Add(ActionButton("ホーム画面へ", () => _compositor?.ShowHome()));
        panel.Children.Add(ActionButton("Preview Studioへ戻る", () => _compositor?.ReturnToPreviewApp()));
        root.Children.Add(panel);
        return root;
    }

    private void AddAppIcon(Panel panel, string title, string glyph, string color, Action action)
    {
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(4, 4, 4, 18) };
        var button = new Button
        {
            Content = glyph,
            Width = 64,
            Height = 64,
            FontSize = 28,
            Foreground = Brushes.White,
            Background = Brush(color),
            BorderBrush = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) => action();
        stack.Children.Add(button);
        stack.Children.Add(new TextBlock { Text = title, FontSize = 11, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
        panel.Children.Add(stack);
    }

    private void AddDockIcon(Panel panel, string glyph, string name)
    {
        var button = new Button { Content = glyph, FontSize = 26, Height = 52, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brush("#1D2634") };
        button.Click += (_, _) => _compositor?.LaunchSystemApp(name);
        panel.Children.Add(button);
    }

    private Button SystemTile(string title, bool active, Action action)
    {
        var button = new Button
        {
            Content = title,
            MinHeight = 54,
            Margin = new Thickness(5),
            Padding = new Thickness(10),
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Background = Brush(active ? "#2368A8" : "#3B4658"),
            BorderBrush = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)),
            BorderThickness = new Thickness(1)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private Button ActionButton(string title, Action action)
    {
        var button = new Button
        {
            Content = title,
            MinHeight = 42,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(12, 7, 12, 7),
            Foreground = Brushes.White,
            Background = Brush("#1F7FE5"),
            BorderBrush = Brushes.Transparent,
            FontWeight = FontWeights.SemiBold
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static UIElement Title(string title, string subtitle)
    {
        return new StackPanel
        {
            Margin = new Thickness(2, 0, 2, 15),
            Children =
            {
                new TextBlock { Text = title, FontSize = 25, FontWeight = FontWeights.Bold, Foreground = Brushes.White },
                new TextBlock { Text = subtitle, FontSize = 12, Foreground = Brush("#C4CEDD"), Margin = new Thickness(0, 3, 0, 0) }
            }
        };
    }

    private static Border GlassCard(string title, string description)
    {
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 5, 0, 12),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
                    new TextBlock { Text = description, FontSize = 12, Foreground = Brush("#E0E7F1"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0) }
                }
            }
        };
    }

    private static LinearGradientBrush WallpaperBrush()
    {
        var stops = new GradientStopCollection
        {
            new(Color.FromRgb(42, 112, 178), 0),
            new(Color.FromRgb(82, 84, 160), 0.48),
            new(Color.FromRgb(190, 105, 133), 1)
        };
        return new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 1));
    }

    private static SolidColorBrush Brush(string value)
        => (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;
}
