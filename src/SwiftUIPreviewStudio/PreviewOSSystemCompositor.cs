using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Owns the system-level visual layers that sit around a preview application.
/// This is a PreviewOS implementation, not Apple's SpringBoard or UIKit.
/// </summary>
internal sealed class PreviewOSSystemCompositor
{
    internal const double TabBarHeight = 58;
    public void DrawHomeScreen(DrawingContext dc, double width, double height, PreviewOSRuntime runtime)
    {
        var bounds = new Rect(0, 0, width, height);
        PreviewOSLiquidGlass.DrawWallpaper(dc, bounds);

        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        // The reference home screen starts with a large, tactile weather widget;
        // system time remains in the status bar rather than being duplicated here.
        var widget = new Rect(16 * scale, 126 * scale, width - 32 * scale, 132 * scale);
        PreviewOSLiquidGlass.DrawPanel(dc, widget, 27 * scale, 1.25);
        DrawText(dc, "東京", new Rect(widget.X + 17 * scale, widget.Y + 13 * scale,
            widget.Width * 0.56, 22 * scale), Color.FromRgb(255, 255, 255),
            16 * scale, true, TextAlignment.Left);
        DrawText(dc, "—°", new Rect(widget.X + 14 * scale, widget.Y + 39 * scale,
            widget.Width * 0.58, 66 * scale), Colors.White,
            52 * scale, false, TextAlignment.Left);
        DrawText(dc, "WEATHER PREVIEW", new Rect(widget.X + 19 * scale,
            widget.Y + 105 * scale, widget.Width * 0.58, 14 * scale),
            Color.FromArgb(220, 255, 255, 255), 8 * scale, true, TextAlignment.Left);

        var weatherCenter = new Point(widget.Right - 54 * scale, widget.Y + 47 * scale);
        dc.DrawEllipse(new RadialGradientBrush(Color.FromRgb(255, 242, 184),
                Color.FromRgb(255, 169, 70)),
            null, weatherCenter, 20 * scale, 20 * scale);
        DrawText(dc, "天気", new Rect(widget.Right - 105 * scale,
            widget.Y + 79 * scale, 88 * scale, 18 * scale),
            Colors.White, 12 * scale, true, TextAlignment.Center);
        DrawText(dc, "データ未接続", new Rect(widget.Right - 112 * scale,
            widget.Y + 99 * scale, 102 * scale, 15 * scale),
            Color.FromArgb(210, 255, 255, 255), 8 * scale, false, TextAlignment.Center);

        var iconStyles = new Dictionary<string, (string Glyph, Color Color)>
        {
            ["Preview"] = ("P", Color.FromRgb(0, 122, 255)),
            ["Calendar"] = ("28", Color.FromRgb(255, 255, 255)),
            ["Photos"] = ("✿", Color.FromRgb(255, 255, 255)),
            ["Settings"] = ("⚙", Color.FromRgb(115, 125, 145)),
            ["Safari"] = ("◉", Color.FromRgb(45, 150, 245)),
            ["Files"] = ("▤", Color.FromRgb(74, 165, 245)),
            ["Music"] = ("♫", Color.FromRgb(238, 78, 112)),
            ["Camera"] = ("◉", Color.FromRgb(58, 64, 75)),
            ["Clock"] = ("◷", Color.FromRgb(35, 40, 50)),
            ["Calculator"] = ("＋", Color.FromRgb(75, 82, 96)),
            ["Notes"] = ("▤", Color.FromRgb(255, 205, 66))
        };
        var icons = runtime.CurrentHomeScreenApps
            .Select(name => (Title: name, Glyph: iconStyles[name].Glyph, Color: iconStyles[name].Color))
            .ToArray();
        var tile = 56 * scale;
        var columnGap = Math.Max(12 * scale, (width - 4 * tile - 42 * scale) / 3);
        var firstX = 21 * scale;
        var firstY = 279 * scale;
        for (var i = 0; i < icons.Length; i++)
        {
            var row = i / 4;
            var column = i % 4;
            var x = firstX + column * (tile + columnGap);
            var y = firstY + row * 98 * scale;
            DrawAppIcon(dc, new Rect(x, y, tile, tile), icons[i].Glyph, icons[i].Color, scale,
                i == runtime.HomeScreenSelectedSlot && runtime.HomeScreenEditing);
            if (runtime.HomeScreenEditing)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 69, 58)), null,
                    new Point(x + 3 * scale, y + 3 * scale), 8 * scale, 8 * scale);
                DrawText(dc, "−", new Rect(x - 3 * scale, y - 5 * scale, 12 * scale, 15 * scale),
                    Colors.White, 10 * scale, true, TextAlignment.Center);
            }
            DrawText(dc, icons[i].Title, new Rect(x - 9 * scale, y + tile + 4 * scale,
                tile + 18 * scale, 16 * scale), Colors.White, 9.5 * scale, false,
                TextAlignment.Center);
        }

        if (runtime.HomeScreenEditing)
            DrawText(dc, "ホーム画面を編集", new Rect(20 * scale, height - 151 * scale,
                width - 40 * scale, 18 * scale), Colors.White, 10 * scale, true, TextAlignment.Center);

        var pageDots = new Rect(width / 2 - 16 * scale, height - 158 * scale, 32 * scale, 8 * scale);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(runtime.HomeScreenPage == 0 ? (byte)255 : (byte)90, 255, 255, 255)),
            null, new Point(pageDots.X + 7 * scale, pageDots.Y + 4 * scale), 3 * scale, 3 * scale);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(runtime.HomeScreenPage == 1 ? (byte)255 : (byte)90, 255, 255, 255)),
            null, new Point(pageDots.X + 23 * scale, pageDots.Y + 4 * scale), 3 * scale, 3 * scale);

        var searchPill = new Rect(width / 2 - 42 * scale, height - 143 * scale,
            84 * scale, 24 * scale);
        PreviewOSLiquidGlass.DrawPanel(dc, searchPill, 13 * scale, 0.82);
        DrawText(dc, "⌕  検索", searchPill, Colors.White, 10 * scale, true,
            TextAlignment.Center);

        var dock = new Rect(12 * scale, height - 102 * scale, width - 24 * scale, 69 * scale);
        PreviewOSLiquidGlass.DrawPanel(dc, dock, 23 * scale, 1.25);

        var dockIcons = new (string Glyph, Color Color)[]
        {
            ("P", Color.FromRgb(0, 122, 255)),
            ("◉", Color.FromRgb(45, 150, 245)),
            ("✿", Color.FromRgb(255, 255, 255)),
            ("⚙", Color.FromRgb(112, 122, 140))
        };
        var dockTile = 46 * scale;
        var dockGap = (dock.Width - 4 * dockTile) / 5;
        for (var i = 0; i < dockIcons.Length; i++)
        {
            var x = dock.X + dockGap + i * (dockTile + dockGap);
            DrawAppIcon(dc, new Rect(x, dock.Y + 11 * scale, dockTile, dockTile),
                dockIcons[i].Glyph, dockIcons[i].Color, scale, i == 0);
        }
    }

    public void DrawControlCenter(
        DrawingContext dc,
        double width,
        double height,
        PreviewOSRuntime runtime)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        // Keep the Control Center readable over arbitrary app content. The earlier
        // low-alpha scrim let underlying labels bleed through the tiles and sliders.
        dc.DrawRectangle(
            new LinearGradientBrush(
                Color.FromArgb(246, 13, 20, 37),
                Color.FromArgb(239, 31, 42, 65), 90),
            null, new Rect(0, 0, width, height));
        dc.DrawEllipse(
            new RadialGradientBrush(Color.FromArgb(42, 128, 174, 255),
                Color.FromArgb(0, 128, 174, 255)),
            null, new Point(width * 0.22, height * 0.22),
            width * 0.72, height * 0.34);

        var panel = new Rect(12 * scale, 12 * scale,
            width - 24 * scale, height - 24 * scale);
        PreviewOSLiquidGlass.DrawPanel(dc, panel, 28 * scale, 1.4);

        if (runtime.ControlCenterDetail is "wifi" or "bluetooth")
        {
            DrawControlCenterDetail(dc, panel, scale, runtime);
            return;
        }

        DrawText(dc, "Control Center", new Rect(panel.X + 19 * scale,
            panel.Y + 45 * scale, panel.Width - 38 * scale, 24 * scale),
            Colors.White, 18 * scale, true, TextAlignment.Left);
        DrawText(dc, "PreviewOS system controls", new Rect(panel.X + 19 * scale,
            panel.Y + 71 * scale, panel.Width - 38 * scale, 18 * scale),
            Color.FromRgb(190, 199, 216), 10 * scale, false, TextAlignment.Left);

        var gap = 10 * scale;
        var tileWidth = (panel.Width - 3 * gap - 38 * scale) / 2;
        var tileHeight = 75 * scale;
        var startX = panel.X + 19 * scale;
        var startY = panel.Y + 97 * scale;
        DrawToggleTile(dc, new Rect(startX, startY, tileWidth, tileHeight),
            "Wi-Fi", "◉", runtime.WifiEnabled, scale);
        DrawToggleTile(dc, new Rect(startX + tileWidth + gap, startY, tileWidth, tileHeight),
            "Bluetooth", "ᛒ", runtime.BluetoothEnabled, scale);
        DrawToggleTile(dc, new Rect(startX, startY + tileHeight + gap, tileWidth, tileHeight),
            "Airplane Mode", "✈", runtime.AirplaneModeEnabled, scale);
        DrawToggleTile(dc, new Rect(startX + tileWidth + gap,
            startY + tileHeight + gap, tileWidth, tileHeight),
            "Focus", "☾", runtime.FocusEnabled, scale);

        var quickToggleY = startY + tileHeight * 2 + gap * 2 + 8 * scale;
        var quickToggleHeight = 56 * scale;
        DrawToggleTile(dc, new Rect(startX, quickToggleY, tileWidth, quickToggleHeight),
            "Flashlight", "ϟ", runtime.FlashlightEnabled, scale);
        DrawToggleTile(dc, new Rect(startX + tileWidth + gap, quickToggleY,
            tileWidth, quickToggleHeight), "Notifications", "◌", runtime.NotificationsEnabled, scale);

        var sliderTop = startY + tileHeight * 2 + gap * 2 + 86 * scale;
        var sliderHeight = Math.Max(250 * scale, panel.Bottom - sliderTop - 62 * scale);
        var sliderWidth = (panel.Width - 3 * gap - 38 * scale) / 2;
        DrawVerticalSliderTile(dc, new Rect(startX, sliderTop, sliderWidth, sliderHeight),
            "Brightness", runtime.Brightness, scale, "☼");
        DrawVerticalSliderTile(dc, new Rect(startX + sliderWidth + gap, sliderTop,
            sliderWidth, sliderHeight), "Volume", runtime.Volume, scale, "◖");

        DrawText(dc, "Swipe up to return to Preview", new Rect(panel.X + 18 * scale,
            panel.Bottom - 35 * scale, panel.Width - 36 * scale, 18 * scale),
            Color.FromRgb(205, 213, 229), 10 * scale, false, TextAlignment.Center);
    }

    private static void DrawControlCenterDetail(
        DrawingContext dc, Rect panel, double scale, PreviewOSRuntime runtime)
    {
        var isWifi = runtime.ControlCenterDetail == "wifi";
        var title = isWifi ? "Wi-Fi" : "Bluetooth";
        var enabled = isWifi ? runtime.WifiEnabled : runtime.BluetoothEnabled;
        var glyph = isWifi ? "◉" : "ᛒ";
        DrawText(dc, "‹  Control Center", new Rect(panel.X + 20 * scale,
            panel.Y + 35 * scale, panel.Width - 40 * scale, 26 * scale),
            Color.FromRgb(190, 215, 255), 13 * scale, true, TextAlignment.Left);
        DrawText(dc, glyph, new Rect(panel.X + 24 * scale, panel.Y + 125 * scale,
            panel.Width - 48 * scale, 62 * scale), Colors.White, 46 * scale, true, TextAlignment.Center);
        DrawText(dc, title, new Rect(panel.X + 24 * scale, panel.Y + 191 * scale,
            panel.Width - 48 * scale, 34 * scale), Colors.White, 24 * scale, true, TextAlignment.Center);
        DrawText(dc, enabled ? "Connected" : "Off", new Rect(panel.X + 24 * scale,
            panel.Y + 227 * scale, panel.Width - 48 * scale, 22 * scale),
            enabled ? Color.FromRgb(119, 220, 177) : Color.FromRgb(198, 205, 218),
            12 * scale, false, TextAlignment.Center);

        var action = new Rect(panel.X + 28 * scale, panel.Y + 300 * scale,
            panel.Width - 56 * scale, 62 * scale);
        DrawToggleTile(dc, action, enabled ? $"Turn {title} Off" : $"Turn {title} On",
            glyph, enabled, scale);
        DrawText(dc, isWifi
                ? "Manage the simulated wireless connection for this PreviewOS device."
                : "Manage simulated nearby accessories. No host Bluetooth device is changed.",
            new Rect(panel.X + 34 * scale, panel.Y + 360 * scale,
                panel.Width - 68 * scale, 70 * scale),
            Color.FromRgb(202, 211, 228), 11 * scale, false, TextAlignment.Center);
        DrawText(dc, "Tap the control above to change its state", new Rect(panel.X + 24 * scale,
            panel.Bottom - 55 * scale, panel.Width - 48 * scale, 20 * scale),
            Color.FromRgb(185, 197, 218), 10 * scale, false, TextAlignment.Center);
    }

    private static void DrawVerticalSliderTile(
        DrawingContext dc, Rect rect, string title, double value, double scale, string glyph)
    {
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromArgb(108, 255, 255, 255),
                Color.FromArgb(43, 255, 255, 255), 90),
            new Pen(new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)), 0.8 * scale),
            rect, 23 * scale, 23 * scale);

        DrawText(dc, glyph, new Rect(rect.X, rect.Y + 15 * scale,
            rect.Width, 30 * scale), Colors.White, 22 * scale, true, TextAlignment.Center);
        DrawText(dc, title, new Rect(rect.X + 5 * scale, rect.Y + 49 * scale,
            rect.Width - 10 * scale, 19 * scale), Colors.White, 10 * scale,
            true, TextAlignment.Center);

        var trackWidth = 42 * scale;
        var trackHeight = Math.Max(120 * scale, rect.Height - 105 * scale);
        var track = new Rect(rect.X + (rect.Width - trackWidth) / 2,
            rect.Y + 78 * scale, trackWidth, trackHeight);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(85, 12, 18, 30)),
            null, track, trackWidth / 2, trackWidth / 2);

        var normalized = Math.Clamp(value, 0, 1);
        var fillHeight = track.Height * normalized;
        var fill = new Rect(track.X, track.Bottom - fillHeight, track.Width, fillHeight);
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromRgb(255, 255, 255),
                Color.FromRgb(177, 211, 255), 90),
            null, fill, trackWidth / 2, trackWidth / 2);

        var thumbY = track.Bottom - track.Height * normalized;
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
            new Pen(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), 1 * scale),
            new Point(track.X + track.Width / 2, thumbY),
            6 * scale, 6 * scale);
        DrawText(dc, $"{normalized:P0}", new Rect(rect.X, rect.Bottom - 27 * scale,
            rect.Width, 17 * scale), Color.FromRgb(221, 230, 244),
            10 * scale, true, TextAlignment.Center);
    }

    public void DrawSystemChrome(
        DrawingContext dc,
        double width,
        double height,
        PreviewOSRuntime runtime,
        bool prefersLightContent)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        var foreground = prefersLightContent || runtime.DisplayMode != PreviewOSDisplayMode.App
            ? Colors.White
            : Color.FromRgb(28, 31, 38);

        DrawText(dc, DateTime.Now.ToString("H:mm", CultureInfo.CurrentCulture),
            new Rect(25 * scale, 15 * scale, 52 * scale, 22 * scale),
            foreground, 12 * scale, true, TextAlignment.Left);
        // iPhone-like status indicators: cellular bars, Wi-Fi glyph and a live battery meter.
        var statusRight = width - 18 * scale;
        var battery = new Rect(statusRight - 27 * scale, 18 * scale, 23 * scale, 11 * scale);
        dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(foreground), 1.15 * scale),
            battery, 3 * scale, 3 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(foreground), null,
            new Rect(battery.Right + 1.5 * scale, battery.Y + 3 * scale,
                2 * scale, 5 * scale), 1 * scale, 1 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(foreground), null,
            new Rect(battery.X + 1.5 * scale, battery.Y + 1.5 * scale,
                Math.Max(1, (battery.Width - 3 * scale) * runtime.BatteryPercent / 100d),
                battery.Height - 3 * scale), 1.5 * scale, 1.5 * scale);

        var signalX = statusRight - 78 * scale;
        for (var bar = 0; bar < 4; bar++)
        {
            var barHeight = (4 + bar * 2.1) * scale;
            dc.DrawRoundedRectangle(new SolidColorBrush(foreground), null,
                new Rect(signalX + bar * 4.2 * scale, 28 * scale - barHeight,
                    2.7 * scale, barHeight), 1 * scale, 1 * scale);
        }
        DrawText(dc, runtime.WifiEnabled && !runtime.AirplaneModeEnabled ? "◔" : "×",
            new Rect(statusRight - 57 * scale, 13 * scale, 18 * scale, 19 * scale),
            foreground, 13 * scale, true, TextAlignment.Center);

        var islandWidth = runtime.DynamicIslandExpanded ? 360 * scale : 112 * scale;
        var islandHeight = runtime.DynamicIslandExpanded ? 148 * scale : 31 * scale;
        var island = new Rect((width - islandWidth) / 2, 6 * scale, islandWidth, islandHeight);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(250, 3, 5, 10)),
            new Pen(new SolidColorBrush(Color.FromArgb(92, 210, 225, 255)), 0.9 * scale),
            island, runtime.DynamicIslandExpanded ? 32 * scale : islandHeight / 2,
            runtime.DynamicIslandExpanded ? 32 * scale : islandHeight / 2);
        if (runtime.DynamicIslandExpanded)
        {
            var art = new Rect(island.X + 17 * scale, island.Y + 17 * scale, 46 * scale, 46 * scale);
            var artBrush = new LinearGradientBrush(Color.FromRgb(255, 93, 126),
                Color.FromRgb(95, 46, 234), 42);
            dc.DrawRoundedRectangle(artBrush, null, art, 11 * scale, 11 * scale);
            DrawText(dc, "♫", art, Colors.White, 24 * scale, true, TextAlignment.Center);
            DrawText(dc, runtime.CurrentMusicTrack,
                new Rect(art.Right + 12 * scale, art.Y + 1 * scale, island.Width - 108 * scale, 20 * scale),
                Colors.White, 13 * scale, true, TextAlignment.Left);
            DrawText(dc, "PreviewOS Music",
                new Rect(art.Right + 12 * scale, art.Y + 23 * scale, island.Width - 108 * scale, 17 * scale),
                Color.FromRgb(174, 183, 201), 10 * scale, false, TextAlignment.Left);
            var progress = new Rect(island.X + 18 * scale, island.Y + 76 * scale,
                island.Width - 36 * scale, 3.5 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)),
                null, progress, 2 * scale, 2 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Colors.White), null,
                new Rect(progress.X, progress.Y, progress.Width * 0.42, progress.Height), 2 * scale, 2 * scale);
            DrawText(dc, "⏮", new Rect(island.X + 75 * scale, island.Y + 91 * scale, 52 * scale, 38 * scale),
                Colors.White, 22 * scale, true, TextAlignment.Center);
            DrawText(dc, runtime.MusicPlaying ? "Ⅱ" : "▶",
                new Rect(island.X + 154 * scale, island.Y + 91 * scale, 52 * scale, 38 * scale),
                Colors.White, 23 * scale, true, TextAlignment.Center);
            DrawText(dc, "⏭", new Rect(island.X + 233 * scale, island.Y + 91 * scale, 52 * scale, 38 * scale),
                Colors.White, 22 * scale, true, TextAlignment.Center);
        }
        else
        {
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 30, 38, 55)), null,
                new Point(width / 2 + 43 * scale, 22.5 * scale), 5 * scale, 5 * scale);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(80, 94, 113, 148)), null,
                new Point(width / 2 + 43 * scale, 22.5 * scale), 2.2 * scale, 2.2 * scale);
        }

        if (runtime.DisplayMode == PreviewOSDisplayMode.App &&
            runtime.Root?.Type == "TabView" && runtime.Root.Children.Count > 0)
            DrawTabBar(dc, width, height, runtime, scale);

        var indicatorColor = prefersLightContent || runtime.DisplayMode != PreviewOSDisplayMode.App
            ? Colors.White
            : Color.FromRgb(27, 29, 34);
        dc.DrawRoundedRectangle(new SolidColorBrush(indicatorColor), null,
            new Rect((width - 108 * scale) / 2, height - 13 * scale,
                108 * scale, 4 * scale), 3 * scale, 3 * scale);
    }

    private static void DrawTabBar(
        DrawingContext dc, double width, double height, PreviewOSRuntime runtime, double scale)
    {
        var tabs = runtime.Root!.Children;
        if (tabs.Count == 0) return;

        var bottomInset = runtime.Device.SafeArea.Bottom * scale;
        var barHeight = TabBarHeight * scale;
        var horizontalInset = 16 * scale;
        var bar = new Rect(horizontalInset, height - bottomInset - barHeight - 7 * scale,
            width - horizontalInset * 2, barHeight);
        var radius = barHeight / 2;

        // Dark, translucent optical-glass base from the supplied iOS reference.
        dc.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromArgb(72, 0, 0, 0)), null,
            new Rect(bar.X, bar.Y + 3 * scale, bar.Width, bar.Height),
            radius, radius);
        var glassStops = new GradientStopCollection
        {
            new(Color.FromArgb(188, 42, 45, 57), 0),
            new(Color.FromArgb(218, 16, 18, 27), 0.48),
            new(Color.FromArgb(204, 29, 31, 43), 1)
        };
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(glassStops, new Point(0, 0), new Point(0, 1)),
            new Pen(new SolidColorBrush(Color.FromArgb(112, 255, 255, 255)), 0.85 * scale),
            bar, radius, radius);

        var topSheen = new Rect(bar.X + 2 * scale, bar.Y + 1 * scale,
            Math.Max(0, bar.Width - 4 * scale), bar.Height * 0.38);
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromArgb(52, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255), 90),
            null, topSheen, radius, radius);
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)),
                0.7 * scale),
            new Point(bar.X + radius, bar.Y + 1 * scale),
            new Point(bar.Right - radius, bar.Y + 1 * scale));
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(42, 255, 255, 255)),
                0.7 * scale),
            new Point(bar.X + radius, bar.Bottom - 1 * scale),
            new Point(bar.Right - radius, bar.Bottom - 1 * scale));

        var cellWidth = bar.Width / tabs.Count;
        for (var i = 0; i < tabs.Count; i++)
        {
            var selected = i == runtime.SelectedTabIndex;
            var cell = new Rect(bar.X + i * cellWidth, bar.Y, cellWidth, bar.Height);
            var icon = tabs[i].IconName switch
            {
                "house" or "house.fill" => "⌂",
                "gear" or "gearshape" => "⚙",
                "heart" or "heart.fill" => "♥",
                "star" or "star.fill" => "★",
                "person" or "person.fill" => "●",
                "magnifyingglass" => "⌕",
                "bookmark" or "bookmark.fill" => "▣",
                "bell" or "bell.fill" => "♢",
                _ => "●"
            };
            var foreground = selected
                ? Color.FromRgb(116, 178, 255)
                : Color.FromArgb(238, 247, 249, 255);
            DrawText(dc, icon,
                new Rect(cell.X, cell.Y + 5 * scale, cell.Width, 23 * scale),
                foreground, 20 * scale, true, TextAlignment.Center);
            DrawText(dc,
                string.IsNullOrWhiteSpace(tabs[i].TabTitle) ? $"Tab {i + 1}" : tabs[i].TabTitle,
                new Rect(cell.X + 2 * scale, cell.Y + 31 * scale,
                    cell.Width - 4 * scale, 14 * scale),
                selected ? Color.FromRgb(150, 195, 255) : Color.FromArgb(226, 255, 255, 255),
                9 * scale, selected, TextAlignment.Center);
        }

        if (runtime.TabBarLensActive)
        {
            var lensIndex = Math.Clamp((int)(runtime.TabBarLensX * tabs.Count), 0, tabs.Count - 1);
            var centerX = bar.X + Math.Clamp(runtime.TabBarLensX * bar.Width,
                cellWidth / 2, bar.Width - cellWidth / 2);
            var lensWidth = Math.Min(cellWidth + 5 * scale, bar.Width / tabs.Count + 8 * scale);
            var lensRect = new Rect(centerX - lensWidth / 2, bar.Y + 3 * scale,
                lensWidth, bar.Height - 6 * scale);
            var lensStops = new GradientStopCollection
            {
                new(Color.FromArgb(94, 255, 255, 255), 0),
                new(Color.FromArgb(44, 170, 204, 255), 0.52),
                new(Color.FromArgb(70, 255, 255, 255), 1)
            };
            dc.DrawRoundedRectangle(
                new LinearGradientBrush(lensStops, new Point(0, 0), new Point(0, 1)),
                new Pen(new SolidColorBrush(Color.FromArgb(166, 255, 255, 255)),
                    0.9 * scale),
                lensRect, lensRect.Height / 2, lensRect.Height / 2);
            dc.DrawRoundedRectangle(
                new LinearGradientBrush(Color.FromArgb(48, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), 90),
                null,
                new Rect(lensRect.X + 2 * scale, lensRect.Y + 1 * scale,
                    Math.Max(1, lensRect.Width - 4 * scale), lensRect.Height * 0.45),
                lensRect.Height / 2, lensRect.Height / 2);

            var icon = tabs[lensIndex].IconName switch
            {
                "house" or "house.fill" => "⌂",
                "gear" or "gearshape" => "⚙",
                "heart" or "heart.fill" => "♥",
                "star" or "star.fill" => "★",
                "person" or "person.fill" => "●",
                "magnifyingglass" => "⌕",
                "bookmark" or "bookmark.fill" => "▣",
                "bell" or "bell.fill" => "♢",
                _ => "●"
            };
            DrawText(dc, icon,
                new Rect(lensRect.X, lensRect.Y + 2 * scale,
                    lensRect.Width, 28 * scale),
                Color.FromRgb(158, 203, 255), 24 * scale, true, TextAlignment.Center);
            DrawText(dc,
                string.IsNullOrWhiteSpace(tabs[lensIndex].TabTitle)
                    ? $"Tab {lensIndex + 1}" : tabs[lensIndex].TabTitle,
                new Rect(lensRect.X + 1 * scale, lensRect.Y + 31 * scale,
                    lensRect.Width - 2 * scale, 12 * scale),
                Color.FromRgb(191, 220, 255), 8.5 * scale, true, TextAlignment.Center);
        }
    }

    public void DrawLockScreen(DrawingContext dc, double width, double height, PreviewOSRuntime runtime)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        var wallpaper = new LinearGradientBrush(
            Color.FromRgb(20, 42, 82), Color.FromRgb(88, 73, 145), 78);
        PreviewOSLiquidGlass.DrawWallpaper(dc, new Rect(0, 0, width, height), lockScreen: true);

        DrawText(dc, "PreviewOS", new Rect(18 * scale, 92 * scale,
            width - 36 * scale, 20 * scale), Color.FromArgb(224, 255, 255, 255),
            12 * scale, true, TextAlignment.Center);
        DrawText(dc, DateTime.Now.ToString("H:mm", CultureInfo.CurrentCulture),
            new Rect(12 * scale, 126 * scale, width - 24 * scale, 86 * scale),
            Colors.White, 76 * scale, false, TextAlignment.Center);
        DrawText(dc, DateTime.Now.ToString("M月d日 dddd", CultureInfo.CurrentCulture),
            new Rect(20 * scale, 212 * scale, width - 40 * scale, 27 * scale),
            Colors.White, 15 * scale, true, TextAlignment.Center);

        var notification = new Rect(16 * scale, 326 * scale, width - 32 * scale, 95 * scale);
        PreviewOSLiquidGlass.DrawPanel(dc, notification, 20 * scale, 1.15);
        DrawText(dc, "◈  PreviewOS", new Rect(notification.X + 15 * scale,
            notification.Y + 10 * scale, notification.Width - 30 * scale, 18 * scale),
            Colors.White, 11 * scale, true, TextAlignment.Left);
        DrawText(dc, "プレビュー端末はロック中です。", new Rect(notification.X + 15 * scale,
            notification.Y + 38 * scale, notification.Width - 30 * scale, 24 * scale),
            Colors.White, 13 * scale, false, TextAlignment.Left);
        // Lock-screen glanceable widgets and camera / flashlight quick actions.
        var widgetY = height - 222 * scale;
        var widgetWidth = (width - 42 * scale) / 2;
        DrawLockWidget(dc, new Rect(14 * scale, widgetY, widgetWidth, 72 * scale),
            "WEATHER", "☀  18°", "晴れ", scale);
        DrawLockWidget(dc, new Rect(28 * scale + widgetWidth, widgetY, widgetWidth, 72 * scale),
            "BATTERY", $"▰  {runtime.BatteryPercent}%", "PreviewOS", scale);
        DrawLockQuickAction(dc, new Rect(34 * scale, height - 137 * scale,
            52 * scale, 52 * scale), "ϟ", scale);
        DrawLockQuickAction(dc, new Rect(width - 86 * scale, height - 137 * scale,
            52 * scale, 52 * scale), "◉", scale);
        DrawText(dc, "上にスワイプしてロック解除",
            new Rect(20 * scale, height - 69 * scale, width - 40 * scale, 22 * scale),
            Color.FromArgb(235, 255, 255, 255), 10 * scale, true, TextAlignment.Center);
    }

    public void DrawNotificationCenter(DrawingContext dc, double width, double height)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromArgb(246, 18, 25, 40), Color.FromArgb(238, 42, 50, 70), 90),
            null, new Rect(0, 0, width, height));
        DrawText(dc, DateTime.Now.ToString("H:mm", CultureInfo.CurrentCulture),
            new Rect(20 * scale, 76 * scale, width - 40 * scale, 58 * scale),
            Colors.White, 48 * scale, false, TextAlignment.Left);
        DrawText(dc, DateTime.Now.ToString("M月d日 dddd", CultureInfo.CurrentCulture),
            new Rect(22 * scale, 136 * scale, width - 44 * scale, 22 * scale),
            Color.FromRgb(198, 207, 223), 13 * scale, true, TextAlignment.Left);
        DrawText(dc, "通知センター", new Rect(18 * scale, 208 * scale,
            width - 36 * scale, 28 * scale), Colors.White, 19 * scale, true, TextAlignment.Left);

        DrawNotificationCard(dc, new Rect(14 * scale, 250 * scale,
            width - 28 * scale, 104 * scale), "Preview Studio", "プレビューランタイムは正常に動作しています。",
            "今");
        DrawNotificationCard(dc, new Rect(14 * scale, 366 * scale,
            width - 28 * scale, 104 * scale), "PreviewOS", "新しいシステム通知はここに表示されます。",
            "たった今");
        DrawText(dc, "上にスワイプ、またはタップして戻る",
            new Rect(15 * scale, height - 90 * scale, width - 30 * scale, 24 * scale),
            Color.FromRgb(211, 220, 235), 10 * scale, false, TextAlignment.Center);
    }

    public void DrawAppSwitcher(DrawingContext dc, double width, double height, PreviewOSRuntime runtime)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        dc.DrawRectangle(new LinearGradientBrush(
            Color.FromRgb(10, 13, 22), Color.FromRgb(38, 46, 65), 45),
            null, new Rect(0, 0, width, height));
        DrawText(dc, "App Switcher", new Rect(18 * scale, 65 * scale,
            width - 36 * scale, 28 * scale), Colors.White, 21 * scale, true, TextAlignment.Center);
        DrawText(dc, $"{runtime.AppSessions.Count} 個のアプリ", new Rect(18 * scale, 96 * scale,
            width - 36 * scale, 18 * scale), Color.FromRgb(185, 197, 216),
            10 * scale, false, TextAlignment.Center);

        var sessions = runtime.AppSessions.OrderByDescending(x => x.LastActivatedAt).Take(4).ToArray();
        if (sessions.Length == 0)
        {
            DrawText(dc, "起動中のアプリはありません", new Rect(20 * scale, 360 * scale,
                width - 40 * scale, 32 * scale), Colors.White, 14 * scale, false, TextAlignment.Center);
        }
        else
        {
            var cardX = 24 * scale;
            var cardWidth = width - 48 * scale;
            var cardHeight = Math.Min(142 * scale, (height - 235 * scale) / sessions.Length);
            var gap = 9 * scale;
            var firstY = 132 * scale;
            for (var i = 0; i < sessions.Length; i++)
            {
                var session = sessions[i];
                var y = firstY + i * (cardHeight + gap);
                // Layered translucent backing plates create the depth of the iOS
                // app-card stack without changing the established touch target rows.
                var depth = sessions.Length - i - 1;
                var stackOffset = depth * 2.2 * scale;
                var card = new Rect(cardX + depth * 1.1 * scale, y,
                    cardWidth - depth * 2.2 * scale, cardHeight);
                for (var layer = 3; layer >= 1; layer--)
                {
                    var plate = new Rect(card.X + layer * 1.4 * scale,
                        card.Y + layer * 2.1 * scale,
                        card.Width - layer * 2.8 * scale, card.Height);
                    dc.DrawRoundedRectangle(
                        new SolidColorBrush(Color.FromArgb((byte)(24 + layer * 8), 185, 199, 222)),
                        new Pen(new SolidColorBrush(Color.FromArgb(35, 235, 241, 250)), 0.7 * scale),
                        plate, 22 * scale, 22 * scale);
                }
                var active = session.State == PreviewOSAppSessionState.Active;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(245, 247, 251)),
                    new Pen(new SolidColorBrush(active
                        ? Color.FromRgb(76, 151, 255) : Color.FromRgb(215, 220, 230)), active ? 2 : 0.8),
                    card, 22 * scale, 22 * scale);
                // A restrained top highlight gives the card its glass-like edge.
                dc.DrawRoundedRectangle(null,
                    new Pen(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)), 1.1 * scale),
                    new Rect(card.X + 1 * scale, card.Y + 1 * scale,
                        card.Width - 2 * scale, card.Height - 2 * scale),
                    21 * scale, 21 * scale);
                var iconRect = new Rect(card.X + 13 * scale, card.Y + 13 * scale,
                    36 * scale, 36 * scale);
                var accent = (Color)ColorConverter.ConvertFromString(session.Definition.AccentColor);
                dc.DrawRoundedRectangle(new SolidColorBrush(accent), null, iconRect, 10 * scale, 10 * scale);
                DrawText(dc, session.Definition.Glyph, iconRect, Colors.White, 17 * scale,
                    true, TextAlignment.Center);
                DrawText(dc, session.Definition.DisplayName, new Rect(card.X + 60 * scale,
                    card.Y + 16 * scale, card.Width - 110 * scale, 27 * scale),
                    Color.FromRgb(25, 32, 45), 14 * scale, true, TextAlignment.Left);
                DrawText(dc, active ? "使用中" : "一時停止中", new Rect(card.X + 60 * scale,
                    card.Y + 43 * scale, card.Width - 110 * scale, 18 * scale),
                    Color.FromRgb(105, 115, 132), 9 * scale, false, TextAlignment.Left);
                var close = new Rect(card.Right - 43 * scale, card.Y + 12 * scale,
                    30 * scale, 30 * scale);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(225, 229, 236)), null,
                    new Point(close.X + close.Width / 2, close.Y + close.Height / 2),
                    15 * scale, 15 * scale);
                DrawText(dc, "×", close, Color.FromRgb(72, 79, 92), 17 * scale,
                    false, TextAlignment.Center);
                var preview = new Rect(card.X + 12 * scale, card.Y + 59 * scale,
                    card.Width - 24 * scale, Math.Max(28 * scale, card.Height - 70 * scale));
                DrawAppSwitcherPreview(dc, preview, session.Definition.Id,
                    session.Definition.DisplayName, scale);
            }
        }
        DrawText(dc, "カードをタップして切り替え、× で終了",
            new Rect(18 * scale, height - 73 * scale, width - 36 * scale, 20 * scale),
            Color.FromRgb(225, 231, 242), 10 * scale, false, TextAlignment.Center);
    }

    private static void DrawAppSwitcherPreview(
        DrawingContext dc, Rect rect, string appId, string displayName, double scale)
    {
        var background = appId switch
        {
            "settings" => Color.FromRgb(235, 237, 242),
            "music" => Color.FromRgb(35, 38, 52),
            "photos" => Color.FromRgb(220, 229, 241),
            "safari" => Color.FromRgb(226, 237, 249),
            "calculator" => Color.FromRgb(25, 27, 32),
            "clock" => Color.FromRgb(28, 32, 42),
            _ => Color.FromRgb(235, 239, 246)
        };
        dc.DrawRoundedRectangle(new SolidColorBrush(background), null, rect,
            12 * scale, 12 * scale);

        if (appId == "music")
        {
            var art = new Rect(rect.X + 12 * scale, rect.Y + 7 * scale,
                Math.Min(34 * scale, rect.Height - 14 * scale), Math.Min(34 * scale, rect.Height - 14 * scale));
            dc.DrawRoundedRectangle(new LinearGradientBrush(
                Color.FromRgb(236, 96, 115), Color.FromRgb(91, 72, 157), 45),
                null, art, 7 * scale, 7 * scale);
            DrawText(dc, "♫", art, Colors.White, 17 * scale, true, TextAlignment.Center);
            DrawText(dc, "Midnight City", new Rect(art.Right + 9 * scale, rect.Y + 5 * scale,
                rect.Width - art.Width - 30 * scale, 16 * scale),
                appId == "music" ? Colors.White : Color.FromRgb(45, 52, 65),
                9 * scale, true, TextAlignment.Left);
            DrawText(dc, "再生中  •  PreviewOS Music", new Rect(art.Right + 9 * scale,
                rect.Y + 22 * scale, rect.Width - art.Width - 30 * scale, 13 * scale),
                Color.FromRgb(190, 198, 215), 7.5 * scale, false, TextAlignment.Left);
            return;
        }

        if (appId == "calculator")
        {
            DrawText(dc, "0", new Rect(rect.X + 10 * scale, rect.Y + 3 * scale,
                rect.Width - 20 * scale, Math.Max(16 * scale, rect.Height * .34)),
                Colors.White, 16 * scale, false, TextAlignment.Right);
            for (var i = 0; i < 4; i++)
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(75, 80, 91)), null,
                    new Point(rect.X + (18 + i * 34) * scale, rect.Bottom - 12 * scale),
                    8 * scale, 8 * scale);
            return;
        }

        if (appId == "photos")
        {
            var colors = new[] { Color.FromRgb(93, 153, 194), Color.FromRgb(232, 175, 128),
                Color.FromRgb(119, 157, 129), Color.FromRgb(177, 146, 191) };
            for (var i = 0; i < 4; i++)
            {
                var photo = new Rect(rect.X + (8 + i * 37) * scale, rect.Y + 8 * scale,
                    32 * scale, Math.Max(20 * scale, rect.Height - 16 * scale));
                dc.DrawRoundedRectangle(new LinearGradientBrush(colors[i],
                    Color.FromRgb(238, 222, 201), 90), null, photo, 5 * scale, 5 * scale);
            }
            return;
        }

        var heading = appId switch
        {
            "settings" => "設定",
            "safari" => "検索またはWebサイト名",
            "clock" => DateTime.Now.ToString("H:mm", CultureInfo.CurrentCulture),
            "notes" => "メモ",
            "calendar" => DateTime.Now.ToString("M月 d日", CultureInfo.CurrentCulture),
            "preview-studio" => "SwiftUI App Preview",
            _ => displayName
        };
        DrawText(dc, heading, new Rect(rect.X + 12 * scale, rect.Y + 6 * scale,
            rect.Width - 24 * scale, Math.Max(16 * scale, rect.Height * .45)),
            appId == "clock" ? Colors.White : Color.FromRgb(48, 57, 73),
            appId == "clock" ? 17 * scale : 10 * scale, true, TextAlignment.Left);
        var lineCount = Math.Clamp((int)(rect.Height / (13 * scale)), 1, 3);
        for (var i = 0; i < lineCount; i++)
        {
            var line = new Rect(rect.X + 12 * scale, rect.Y + (28 + i * 12) * scale,
                Math.Max(12 * scale, rect.Width * (0.72 - i * .12)), 3 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(65, 105, 119, 143)),
                null, line, 2 * scale, 2 * scale);
        }
    }

    public static bool TryHitAppSwitcherTarget(
        double normalizedX, double normalizedY, IReadOnlyList<PreviewOSAppSession> sessions,
        out long sessionId, out bool closeSession)
    {
        sessionId = 0;
        closeSession = false;
        if (sessions.Count == 0 || normalizedY < 0.15 || normalizedY > 0.82)
            return false;
        var ordered = sessions.OrderByDescending(x => x.LastActivatedAt).Take(4).ToArray();
        const double firstY = 132d / 874d;
        const double cardHeight = 142d / 874d;
        const double gap = 9d / 874d;
        var row = (int)Math.Floor((normalizedY - firstY) / (cardHeight + gap));
        if (row < 0 || row >= ordered.Length) return false;
        var withinRow = (normalizedY - firstY) - row * (cardHeight + gap);
        if (withinRow < 0 || withinRow > cardHeight) return false;
        sessionId = ordered[row].SessionId;
        closeSession = normalizedX >= 0.82;
        return true;
    }

    public void DrawSystemApp(DrawingContext dc, double width, double height, PreviewOSRuntime runtime)
    {
        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        var background = Color.FromRgb(242, 243, 248);
        dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, height));

        if (runtime.ActiveSystemAppName == "Display & Brightness" || runtime.ActiveSystemAppName == "General")
        {
            DrawSettingsDetail(dc, width, runtime, scale);
        }
        else if (runtime.ActiveSystemAppName == "Settings")
        {
            DrawText(dc, "設定", new Rect(20 * scale, 66 * scale,
                width - 40 * scale, 42 * scale), Color.FromRgb(18, 19, 23),
                32 * scale, true, TextAlignment.Left);
            DrawSettingsSearch(dc, new Rect(16 * scale, 116 * scale,
                width - 32 * scale, 39 * scale), scale);
            DrawSettingsProfile(dc, new Rect(16 * scale, 168 * scale,
                width - 32 * scale, 74 * scale), scale);
            DrawSettingsSectionTitle(dc, "接続", 258 * scale, scale);
            DrawSettingsGroup(dc, new Rect(16 * scale, 280 * scale,
                width - 32 * scale, 154 * scale), scale,
                new[] { ("◉", "Wi-Fi", runtime.WifiEnabled ? "接続済み" : "未接続"),
                        ("ᛒ", "Bluetooth", runtime.BluetoothEnabled ? "オン" : "オフ"),
                        ("▣", "モバイル通信", "プレビュー用"),
                        ("✈", "機内モード", runtime.AirplaneModeEnabled ? "オン" : "オフ") });
            DrawSettingsSectionTitle(dc, "システム", 449 * scale, scale);
            DrawSettingsGroup(dc, new Rect(16 * scale, 471 * scale,
                width - 32 * scale, 194 * scale), scale,
                new[] { ("◐", "画面表示と明るさ", "自動"),
                        ("🔔", "通知", runtime.NotificationsEnabled ? "オン" : "オフ"),
                        ("☾", "集中モード", runtime.FocusEnabled ? "オン" : "オフ"),
                        ("⌁", "一般", "情報・ソフトウェアアップデート"),
                        ("▰", "バッテリー", $"{runtime.BatteryPercent}%") });
            DrawSettingsSectionTitle(dc, "プレビュー端末", 681 * scale, scale);
            DrawSettingsGroup(dc, new Rect(16 * scale, 703 * scale,
                width - 32 * scale, 76 * scale), scale,
                new[] { ("◈", "Preview Studio", "実行中") });
        }
        else
        {
            DrawText(dc, runtime.ActiveSystemAppName, new Rect(22 * scale, 72 * scale,
                width - 44 * scale, 38 * scale), Color.FromRgb(25, 31, 43),
                29 * scale, true, TextAlignment.Left);
            switch (runtime.ActiveSystemAppName)
            {
                case "Calculator": DrawCalculator(dc, width, height, runtime, scale); break;
                case "Clock": DrawClock(dc, width, height, runtime, scale); break;
                case "Notes": DrawNotes(dc, width, height, runtime, scale); break;
                case "Music": DrawMusic(dc, width, height, runtime, scale); break;
                case "Photos": DrawPhotos(dc, width, height, runtime, scale); break;
                case "Calendar": DrawCalendar(dc, width, height, runtime, scale); break;
                case "Files": DrawFiles(dc, width, height, runtime, scale); break;
                case "Safari": DrawSafari(dc, width, height, runtime, scale); break;
                case "Camera": DrawCamera(dc, width, height, runtime, scale); break;
                default: DrawGenericSystemAppContent(dc, width, height, runtime.ActiveSystemAppName, scale); break;
            }
        }

        DrawText(dc, "下端から上にスワイプしてホームへ",
            new Rect(18 * scale, height - 65 * scale, width - 36 * scale, 18 * scale),
            Color.FromRgb(110, 119, 136), 9.5 * scale, false, TextAlignment.Center);
    }

    private static void DrawSettingsDetail(DrawingContext dc, double width, PreviewOSRuntime runtime, double scale)
    {
        DrawText(dc, "‹  設定", new Rect(18 * scale, 72 * scale, width - 36 * scale, 30 * scale),
            Color.FromRgb(40, 125, 226), 15 * scale, true, TextAlignment.Left);
        DrawText(dc, runtime.ActiveSystemAppName, new Rect(20 * scale, 122 * scale, width - 40 * scale, 38 * scale),
            Color.FromRgb(25, 31, 43), 26 * scale, true, TextAlignment.Left);
        if (runtime.ActiveSystemAppName == "Display & Brightness")
        {
            DrawSettingsGroup(dc, new Rect(16 * scale, 190 * scale, width - 32 * scale, 110 * scale), scale,
                new[] { ("☼", "明るさ", $"{runtime.Brightness:P0}"), ("◐", "外観", "ライト") });
            var slider = new Rect(34 * scale, 345 * scale, width - 68 * scale, 18 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(205, 210, 218)), null, slider, 9 * scale, 9 * scale);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(42, 126, 235)), null,
                new Rect(slider.X, slider.Y, slider.Width * runtime.Brightness, slider.Height), 9 * scale, 9 * scale);
            dc.DrawEllipse(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(125, 132, 143)), 1),
                new Point(slider.X + slider.Width * runtime.Brightness, slider.Y + slider.Height / 2), 10 * scale, 10 * scale);
            DrawText(dc, "画面の明るさをタップして変更", new Rect(24 * scale, 375 * scale, width - 48 * scale, 24 * scale),
                Color.FromRgb(105, 111, 122), 11 * scale, false, TextAlignment.Center);
            DrawSettingsGroup(dc, new Rect(16 * scale, 430 * scale, width - 32 * scale, 72 * scale), scale,
                new[] { ("☾", "集中モード", runtime.FocusEnabled ? "オン" : "オフ") });
        }
        else
        {
            DrawSettingsGroup(dc, new Rect(16 * scale, 190 * scale, width - 32 * scale, 150 * scale), scale,
                new[] { ("ℹ", "ソフトウェアアップデート", "PreviewOS 26.12"), ("▣", "情報", "PreviewOS Runtime") });
            DrawText(dc, "アップデートを確認", new Rect(22 * scale, 380 * scale, width - 44 * scale, 48 * scale),
                Color.FromRgb(42, 126, 235), 14 * scale, true, TextAlignment.Center);
            DrawText(dc, "この画面はPreviewOSの設定デモです。", new Rect(22 * scale, 445 * scale, width - 44 * scale, 30 * scale),
                Color.FromRgb(112, 118, 130), 11 * scale, false, TextAlignment.Center);
        }
    }
    private static void DrawSettingsSearch(DrawingContext dc, Rect rect, double scale)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(226, 227, 233)),
            null, rect, 11 * scale, 11 * scale);
        DrawText(dc, "⌕  検索", new Rect(rect.X + 11 * scale, rect.Y + 3 * scale,
            rect.Width - 22 * scale, rect.Height - 6 * scale),
            Color.FromRgb(125, 128, 137), 14 * scale, false, TextAlignment.Left);
    }

    private static void DrawSettingsProfile(DrawingContext dc, Rect rect, double scale)
    {
        dc.DrawRoundedRectangle(Brushes.White,
            new Pen(new SolidColorBrush(Color.FromRgb(228, 229, 234)), 0.7),
            rect, 14 * scale, 14 * scale);
        dc.DrawEllipse(new LinearGradientBrush(Color.FromRgb(102, 178, 255),
            Color.FromRgb(44, 104, 210), 45), null,
            new Point(rect.X + 36 * scale, rect.Y + rect.Height / 2), 23 * scale, 23 * scale);
        DrawText(dc, "●", new Rect(rect.X + 17 * scale, rect.Y + 15 * scale,
            38 * scale, 35 * scale), Colors.White, 20 * scale, true, TextAlignment.Center);
        DrawText(dc, "PreviewOS User", new Rect(rect.X + 70 * scale, rect.Y + 14 * scale,
            rect.Width - 100 * scale, 22 * scale), Color.FromRgb(28, 31, 38),
            14 * scale, true, TextAlignment.Left);
        DrawText(dc, "Apple Account のプレビュー", new Rect(rect.X + 70 * scale,
            rect.Y + 39 * scale, rect.Width - 100 * scale, 17 * scale),
            Color.FromRgb(125, 128, 137), 10 * scale, false, TextAlignment.Left);
        DrawText(dc, "›", new Rect(rect.Right - 27 * scale, rect.Y + 19 * scale,
            15 * scale, 30 * scale), Color.FromRgb(164, 166, 173),
            22 * scale, false, TextAlignment.Center);
    }

    private static void DrawSettingsSectionTitle(DrawingContext dc, string title,
        double y, double scale)
    {
        DrawText(dc, title, new Rect(22 * scale, y, 340 * scale, 18 * scale),
            Color.FromRgb(93, 96, 105), 11 * scale, true, TextAlignment.Left);
    }

    private static void DrawSettingsGroup(DrawingContext dc, Rect rect, double scale,
        IReadOnlyList<(string Icon, string Title, string Detail)> rows)
    {
        dc.DrawRoundedRectangle(Brushes.White,
            new Pen(new SolidColorBrush(Color.FromRgb(230, 231, 236)), 0.7),
            rect, 13 * scale, 13 * scale);
        var rowHeight = rect.Height / rows.Count;
        for (var i = 0; i < rows.Count; i++)
        {
            var rowY = rect.Y + i * rowHeight;
            if (i > 0)
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(232, 233, 237)), 0.7),
                    new Point(rect.X + 48 * scale, rowY),
                    new Point(rect.Right - 12 * scale, rowY));
            DrawText(dc, rows[i].Icon, new Rect(rect.X + 10 * scale, rowY + 3 * scale,
                29 * scale, rowHeight - 6 * scale), Color.FromRgb(54, 124, 226),
                15 * scale, true, TextAlignment.Center);
            DrawText(dc, rows[i].Title, new Rect(rect.X + 47 * scale, rowY + 3 * scale,
                rect.Width * 0.48, rowHeight - 6 * scale), Color.FromRgb(29, 31, 37),
                11 * scale, false, TextAlignment.Left);
            DrawText(dc, rows[i].Detail, new Rect(rect.Right - 112 * scale, rowY + 3 * scale,
                88 * scale, rowHeight - 6 * scale), Color.FromRgb(139, 141, 149),
                9 * scale, false, TextAlignment.Right);
            DrawText(dc, "›", new Rect(rect.Right - 19 * scale, rowY + 3 * scale,
                12 * scale, rowHeight - 6 * scale), Color.FromRgb(183, 185, 191),
                16 * scale, false, TextAlignment.Center);
        }
    }

    private static void DrawCalculator(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        DrawText(dc, state.CalculatorExpression, new Rect(24 * scale, 135 * scale,
            width - 48 * scale, 24 * scale), Color.FromRgb(120, 126, 139),
            12 * scale, false, TextAlignment.Right);
        DrawText(dc, state.CalculatorDisplay, new Rect(24 * scale, 160 * scale,
            width - 48 * scale, 70 * scale), Color.FromRgb(24, 28, 36),
            48 * scale, false, TextAlignment.Right);
        string[,] keys = {
            { "AC", "+/-", "%", "÷" }, { "7", "8", "9", "×" },
            { "4", "5", "6", "−" }, { "1", "2", "3", "+" }, { "0", ".", "=", "=" }
        };
        for (var row = 0; row < 5; row++)
        for (var col = 0; col < 4; col++)
        {
            if (row == 4 && col == 3) continue;
            var rect = new Rect((18 + col * 94) * scale, (270 + row * 78) * scale,
                (row == 4 && col == 0 ? 184 : 86) * scale, 68 * scale);
            var key = keys[row, col];
            var op = key is "÷" or "×" or "−" or "+" or "=";
            var utility = row == 0;
            var fill = op ? Color.FromRgb(246, 158, 54) :
                utility ? Color.FromRgb(202, 207, 216) : Color.FromRgb(62, 68, 79);
            dc.DrawRoundedRectangle(new SolidColorBrush(fill), null, rect, 34 * scale, 34 * scale);
            DrawText(dc, key, rect, utility ? Color.FromRgb(26, 30, 38) : Colors.White,
                22 * scale, false, TextAlignment.Center);
        }
    }

    private static void DrawClock(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        var elapsed = state.StopwatchElapsed;
        DrawText(dc, "ストップウォッチ", new Rect(22 * scale, 145 * scale,
            width - 44 * scale, 28 * scale), Color.FromRgb(87, 94, 108),
            14 * scale, false, TextAlignment.Center);
        DrawText(dc, $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}.{elapsed.Milliseconds / 10:00}",
            new Rect(18 * scale, 245 * scale, width - 36 * scale, 78 * scale),
            Color.FromRgb(24, 29, 38), 43 * scale, false, TextAlignment.Center);
        var start = new Rect(55 * scale, 390 * scale, 126 * scale, 54 * scale);
        var reset = new Rect(220 * scale, 390 * scale, 126 * scale, 54 * scale);
        dc.DrawEllipse(new SolidColorBrush(state.StopwatchRunning
            ? Color.FromRgb(255, 225, 225) : Color.FromRgb(221, 246, 229)), null,
            new Point(start.X + start.Width / 2, start.Y + start.Height / 2), 58 * scale, 27 * scale);
        DrawText(dc, state.StopwatchRunning ? "停止" : "開始", start,
            state.StopwatchRunning ? Color.FromRgb(210, 58, 58) : Color.FromRgb(36, 145, 78),
            16 * scale, true, TextAlignment.Center);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(232, 235, 241)), null,
            new Point(reset.X + reset.Width / 2, reset.Y + reset.Height / 2), 58 * scale, 27 * scale);
        DrawText(dc, "リセット", reset, Color.FromRgb(62, 70, 84),
            14 * scale, false, TextAlignment.Center);
    }

    private static void DrawNotes(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        var card = new Rect(16 * scale, 136 * scale, width - 32 * scale, 580 * scale);
        dc.DrawRoundedRectangle(Brushes.White, null, card, 18 * scale, 18 * scale);
        DrawText(dc, "+  新規メモ", new Rect(card.Right - 132 * scale, card.Y + 12 * scale,
            112 * scale, 28 * scale), Color.FromRgb(38, 123, 225),
            12 * scale, true, TextAlignment.Right);
        DrawText(dc, state.SelectedNoteTitle, new Rect(card.X + 18 * scale, card.Y + 55 * scale,
            card.Width - 36 * scale, 34 * scale), Color.FromRgb(35, 39, 48),
            22 * scale, true, TextAlignment.Left);
        DrawText(dc, state.SelectedNoteBody.Length == 0 ? "ここをクリックして入力できます" :
            state.SelectedNoteBody, new Rect(card.X + 18 * scale, card.Y + 100 * scale,
            card.Width - 36 * scale, 260 * scale), Color.FromRgb(72, 78, 90),
            14 * scale, false, TextAlignment.Left);
        DrawText(dc, "キーボードで入力 • Enterで改行 • Backspaceで削除",
            new Rect(card.X + 18 * scale, card.Bottom - 42 * scale,
            card.Width - 36 * scale, 24 * scale), Color.FromRgb(145, 150, 160),
            9 * scale, false, TextAlignment.Left);
    }

    private static void DrawMusic(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        var card = new Rect(22 * scale, 170 * scale, width - 44 * scale, 410 * scale);
        dc.DrawRoundedRectangle(new LinearGradientBrush(
            Color.FromRgb(242, 120, 154), Color.FromRgb(117, 64, 150), 45),
            null, card, 22 * scale, 22 * scale);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)), null,
            new Point(width / 2, card.Y + 132 * scale), 76 * scale, 76 * scale);
        DrawText(dc, "♫", new Rect(width / 2 - 55 * scale, card.Y + 78 * scale,
            110 * scale, 110 * scale), Colors.White, 62 * scale, true, TextAlignment.Center);
        DrawText(dc, state.MusicTrack, new Rect(card.X + 20 * scale, card.Y + 245 * scale,
            card.Width - 40 * scale, 28 * scale), Colors.White, 17 * scale, true, TextAlignment.Center);
        DrawText(dc, "PreviewOS • ローカルデモ", new Rect(card.X + 20 * scale,
            card.Y + 276 * scale, card.Width - 40 * scale, 20 * scale),
            Color.FromRgb(247, 226, 237), 10 * scale, false, TextAlignment.Center);
        DrawText(dc, state.MusicPlaying ? "Ⅱ  一時停止" : "▶  再生",
            new Rect(card.X + 40 * scale, card.Y + 325 * scale, card.Width - 80 * scale, 48 * scale),
            Colors.White, 19 * scale, true, TextAlignment.Center);
        DrawText(dc, state.MusicPlaying ? "再生中（音声出力は未接続）" : "停止中",
            new Rect(24 * scale, card.Bottom + 28 * scale, width - 48 * scale, 22 * scale),
            Color.FromRgb(105, 111, 124), 10 * scale, false, TextAlignment.Center);
    }


    private static void DrawPhotos(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        DrawText(dc, "ライブラリ", new Rect(20 * scale, 130 * scale, width - 40 * scale, 24 * scale),
            Color.FromRgb(80, 85, 96), 13 * scale, true, TextAlignment.Left);
        for (var i = 0; i < 12; i++)
        {
            var col = i % 3;
            var row = i / 3;
            var rect = new Rect((16 + col * 118) * scale, (164 + row * 118) * scale,
                110 * scale, 108 * scale);
            var hue = i * 21;
            var colorA = Color.FromRgb((byte)(70 + hue % 130), (byte)(120 + hue % 90), (byte)(170 + hue % 70));
            var colorB = Color.FromRgb((byte)(190 - hue % 90), (byte)(90 + hue % 100), (byte)(120 + hue % 80));
            dc.DrawRoundedRectangle(new LinearGradientBrush(colorA, colorB, 45), null, rect, 12 * scale, 12 * scale);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), null,
                new Point(rect.X + rect.Width * 0.68, rect.Y + rect.Height * 0.35), 20 * scale, 20 * scale);
            if (state.PhotoSelectedIndex == i)
                dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(35, 126, 245)), 3 * scale),
                    rect, 12 * scale, 12 * scale);
        }
        DrawText(dc, $"選択中：写真 {state.PhotoSelectedIndex + 1} / {state.PhotoCount}",
            new Rect(20 * scale, 650 * scale, width - 40 * scale, 24 * scale),
            Color.FromRgb(70, 77, 91), 11 * scale, false, TextAlignment.Center);
    }

    private static void DrawCalendar(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        DrawText(dc, state.CalendarMonth.ToString("yyyy年 M月", CultureInfo.CurrentCulture),
            new Rect(22 * scale, 142 * scale, width - 44 * scale, 36 * scale),
            Color.FromRgb(28, 32, 40), 24 * scale, true, TextAlignment.Center);
        DrawText(dc, "‹", new Rect(20 * scale, 190 * scale, 55 * scale, 42 * scale),
            Color.FromRgb(38, 123, 225), 27 * scale, true, TextAlignment.Center);
        DrawText(dc, "›", new Rect((width - 75 * scale), 190 * scale, 55 * scale, 42 * scale),
            Color.FromRgb(38, 123, 225), 27 * scale, true, TextAlignment.Center);
        var names = new[] { "日", "月", "火", "水", "木", "金", "土" };
        for (var col = 0; col < 7; col++)
            DrawText(dc, names[col], new Rect((18 + col * 49) * scale, 245 * scale, 42 * scale, 24 * scale),
                Color.FromRgb(120, 126, 138), 11 * scale, true, TextAlignment.Center);
        var offset = (int)new DateTime(state.CalendarMonth.Year, state.CalendarMonth.Month, 1).DayOfWeek;
        var days = DateTime.DaysInMonth(state.CalendarMonth.Year, state.CalendarMonth.Month);
        for (var day = 1; day <= days; day++)
        {
            var index = offset + day - 1;
            var col = index % 7;
            var row = index / 7;
            var rect = new Rect((18 + col * 49) * scale, (278 + row * 54) * scale, 42 * scale, 42 * scale);
            if (day == state.CalendarSelectedDay)
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(43, 125, 235)), null,
                    new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2), 19 * scale, 19 * scale);
            DrawText(dc, day.ToString(CultureInfo.InvariantCulture), rect,
                day == state.CalendarSelectedDay ? Colors.White : Color.FromRgb(35, 40, 49),
                12 * scale, day == state.CalendarSelectedDay, TextAlignment.Center);
        }
        DrawText(dc, $"選択日：{state.CalendarMonth.Month}月{state.CalendarSelectedDay}日",
            new Rect(22 * scale, 640 * scale, width - 44 * scale, 30 * scale),
            Color.FromRgb(75, 82, 96), 13 * scale, true, TextAlignment.Center);
    }

    private static void DrawFiles(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        DrawText(dc, state.FilesCurrentFolder, new Rect(20 * scale, 136 * scale, width - 40 * scale, 28 * scale),
            Color.FromRgb(34, 39, 48), 20 * scale, true, TextAlignment.Left);
        var rows = new[] { "iCloud Drive", "ダウンロード", "書類", "最近削除した項目" };
        var icons = new[] { "☁", "↓", "▤", "⌫" };
        for (var i = 0; i < rows.Length; i++)
        {
            var rect = new Rect(16 * scale, (184 + i * 76) * scale, width - 32 * scale, 66 * scale);
            dc.DrawRoundedRectangle(Brushes.White, null, rect, 12 * scale, 12 * scale);
            DrawText(dc, icons[i], new Rect(rect.X + 14 * scale, rect.Y + 8 * scale, 42 * scale, 48 * scale),
                Color.FromRgb(54, 143, 226), 23 * scale, true, TextAlignment.Center);
            DrawText(dc, rows[i], new Rect(rect.X + 66 * scale, rect.Y + 8 * scale, rect.Width - 90 * scale, 48 * scale),
                Color.FromRgb(38, 43, 52), 13 * scale, false, TextAlignment.Left);
            DrawText(dc, "›", new Rect(rect.Right - 26 * scale, rect.Y + 8 * scale, 18 * scale, 48 * scale),
                Color.FromRgb(155, 160, 170), 20 * scale, false, TextAlignment.Center);
        }
        DrawText(dc, "‹  戻る", new Rect(20 * scale, 510 * scale, 100 * scale, 36 * scale),
            Color.FromRgb(40, 125, 226), 13 * scale, true, TextAlignment.Left);
    }

    private static void DrawSafari(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        var address = new Rect(18 * scale, 140 * scale, width - 36 * scale, 42 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(231, 234, 239)), null, address, 12 * scale, 12 * scale);
        DrawText(dc, "⌕  " + state.SafariAddress, new Rect(address.X + 12 * scale, address.Y + 7 * scale,
            address.Width - 24 * scale, 28 * scale), Color.FromRgb(56, 62, 73), 12 * scale, false, TextAlignment.Left);
        var page = new Rect(18 * scale, 198 * scale, width - 36 * scale, 390 * scale);
        dc.DrawRoundedRectangle(Brushes.White, null, page, 16 * scale, 16 * scale);
        DrawText(dc, "PreviewOS", new Rect(page.X + 20 * scale, page.Y + 50 * scale,
            page.Width - 40 * scale, 38 * scale), Color.FromRgb(32, 108, 204), 27 * scale, true, TextAlignment.Center);
        DrawText(dc, "ブラウザUIプレビュー", new Rect(page.X + 20 * scale, page.Y + 100 * scale,
            page.Width - 40 * scale, 25 * scale), Color.FromRgb(55, 62, 75), 15 * scale, true, TextAlignment.Center);
        DrawText(dc, "外部サイトへの通信は行いません。\nアドレス・タブ状態の操作を確認できます。",
            new Rect(page.X + 25 * scale, page.Y + 150 * scale, page.Width - 50 * scale, 72 * scale),
            Color.FromRgb(115, 121, 133), 11 * scale, false, TextAlignment.Center);
        DrawText(dc, "‹       ›       □ " + state.SafariTabCount + "       ＋",
            new Rect(28 * scale, 610 * scale, width - 56 * scale, 42 * scale),
            Color.FromRgb(50, 113, 190), 16 * scale, true, TextAlignment.Center);
        DrawText(dc, "タブ数：" + state.SafariTabCount,
            new Rect(20 * scale, 660 * scale, width - 40 * scale, 20 * scale),
            Color.FromRgb(125, 130, 141), 10 * scale, false, TextAlignment.Center);
    }

    private static void DrawCamera(DrawingContext dc, double width, double height,
        PreviewOSRuntime runtime, double scale)
    {
        var state = runtime.SystemApps;
        var view = new Rect(12 * scale, 135 * scale, width - 24 * scale, 510 * scale);
        dc.DrawRoundedRectangle(new LinearGradientBrush(
            Color.FromRgb(62, 76, 91), Color.FromRgb(20, 25, 34), 90), null, view, 18 * scale, 18 * scale);
        if (state.CameraGridEnabled)
        {
            for (var i = 1; i <= 2; i++)
            {
                var x = view.X + view.Width * i / 3;
                var y = view.Y + view.Height * i / 3;
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), 1),
                    new Point(x, view.Y), new Point(x, view.Bottom));
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), 1),
                    new Point(view.X, y), new Point(view.Right, y));
            }
        }
        DrawText(dc, "PreviewOS Camera", new Rect(view.X + 15 * scale, view.Y + 20 * scale,
            view.Width - 30 * scale, 26 * scale), Colors.White, 15 * scale, true, TextAlignment.Center);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(245, 245, 245)), new Pen(Brushes.Gray, 2 * scale),
            new Point(width / 2, 610 * scale), 28 * scale, 28 * scale);        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(56, 65, 79)), null,
            new Rect(width - 94 * scale, 590 * scale, 70 * scale, 38 * scale), 10 * scale, 10 * scale);
        DrawText(dc, "格子", new Rect(width - 94 * scale, 590 * scale, 70 * scale, 38 * scale),
            Colors.White, 11 * scale, true, TextAlignment.Center);
        DrawText(dc, "撮影 " + state.CameraCaptureCount + " 枚     " +
            (state.CameraGridEnabled ? "グリッド ON" : "グリッド OFF"),
            new Rect(18 * scale, 660 * scale, width - 36 * scale, 22 * scale),
            Colors.White, 10 * scale, false, TextAlignment.Center);
        DrawText(dc, "実カメラ映像は未接続", new Rect(20 * scale, 350 * scale, width - 40 * scale, 24 * scale),
            Color.FromRgb(225, 230, 237), 12 * scale, false, TextAlignment.Center);
    }

    private static void DrawGenericSystemAppContent(DrawingContext dc, double width,
        double height, string appName, double scale)
    {
        var card = new Rect(16 * scale, 140 * scale, width - 32 * scale, 190 * scale);
        dc.DrawRoundedRectangle(Brushes.White, null, card, 18 * scale, 18 * scale);
        var headline = appName switch
        {
            "Calendar" => DateTime.Now.ToString("M月 d日 dddd", CultureInfo.CurrentCulture),
            "General" => "情報とソフトウェアアップデート",
            "Display & Brightness" => "外観と画面の明るさ",
            "Photos" => "ライブラリ",
            "Safari" => "お気に入り",
            "Files" => "最近使った項目",
            "Music" => "今すぐ聴こう",
            "Camera" => "カメラ",
            _ => appName
        };
        DrawText(dc, headline, new Rect(card.X + 18 * scale, card.Y + 20 * scale,
            card.Width - 36 * scale, 30 * scale), Color.FromRgb(30, 34, 42),
            19 * scale, true, TextAlignment.Left);
        DrawText(dc, appName == "Camera" ? "カメラプレビューは未接続です" :
            "このアプリのプレビュー画面", new Rect(card.X + 18 * scale,
            card.Y + 65 * scale, card.Width - 36 * scale, 24 * scale),
            Color.FromRgb(115, 120, 132), 11 * scale, false, TextAlignment.Left);
        var secondary = new Rect(16 * scale, 346 * scale, width - 32 * scale, 92 * scale);
        dc.DrawRoundedRectangle(Brushes.White, null, secondary, 15 * scale, 15 * scale);
        DrawText(dc, "コンテンツはPreviewOS内で表示されます",
            new Rect(secondary.X + 16 * scale, secondary.Y + 16 * scale,
                secondary.Width - 32 * scale, 22 * scale),
            Color.FromRgb(70, 77, 91), 10 * scale, false, TextAlignment.Left);
    }

    public static bool TryHitSettingsRow(double normalizedY, out string setting)
    {
        setting = string.Empty;
        var y = normalizedY * PreviewOSDeviceProfile.IPhone17Pro.HeightPoints;
        // Coordinates correspond to the grouped rows in the Settings surface.
        if (y is >= 280 and < 318.5) setting = "wifi";
        else if (y is >= 318.5 and < 357) setting = "bluetooth";
        else if (y is >= 357 and < 395.5) setting = "cellular";
        else if (y is >= 395.5 and < 434) setting = "airplane";
        else if (y is >= 471 and < 509.8) setting = "display";
        else if (y is >= 509.8 and < 548.6) setting = "notifications";
        else if (y is >= 548.6 and < 587.4) setting = "focus";
        else if (y is >= 587.4 and < 626.2) setting = "general";
        else if (y is >= 626.2 and < 665) setting = "battery";
        return setting.Length > 0;
    }

    public static bool TryHitSystemAppAction(double normalizedY, out string action)
    {
        action = string.Empty;
        if (normalizedY is >= 0.16 and <= 0.25) action = "lock";
        else if (normalizedY is > 0.25 and <= 0.35) action = "home";
        else if (normalizedY is > 0.35 and <= 0.48) action = "preview";
        else return false;
        return true;
    }

    public static bool TryHitHomeScreenSlot(double normalizedX, double normalizedY, out int slot)
    {
        slot = -1;
        if (normalizedY is < 0.30 or > 0.57) return false;
        var row = normalizedY < 0.445 ? 0 : 1;
        var column = Math.Clamp((int)(normalizedX * 4), 0, 3);
        slot = row * 4 + column;
        return true;
    }

    public static bool TryHitHomeSystemApp(double normalizedX, double normalizedY, out string appName) =>
        TryHitHomeSystemApp(normalizedX, normalizedY, 0, out appName);

    public static bool TryHitHomeSystemApp(double normalizedX, double normalizedY, int page, out string appName)
    {
        appName = string.Empty;
        if (normalizedY is >= 0.30 and <= 0.42)
        {
            if (page == 1)
                appName = normalizedX switch
                {
                    < 0.25 => "Clock", < 0.50 => "Calculator",
                    < 0.75 => "Notes", _ => "Music"
                };
            else if (normalizedX is >= 0.24 and < 0.49) appName = "Calendar";
            else if (normalizedX is >= 0.49 and < 0.74) appName = "Photos";
            else if (normalizedX >= 0.74) appName = "Settings";
        }
        else if (normalizedY is > 0.42 and <= 0.57)
        {
            if (page == 1)
                appName = normalizedX switch
                {
                    < 0.25 => "Safari", < 0.50 => "Files",
                    < 0.75 => "Photos", _ => "Settings"
                };
            else if (normalizedX is < 0.24) appName = "Safari";
            else if (normalizedX is >= 0.24 and < 0.49) appName = "Files";
            else if (normalizedX is >= 0.49 and < 0.74) appName = "Music";
            else appName = "Camera";
        }
        return appName.Length > 0;
    }

    private static void DrawLockWidget(DrawingContext dc, Rect rect, string title,
        string value, string subtitle, double scale)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(74, 255, 255, 255)),
            new Pen(new SolidColorBrush(Color.FromArgb(75, 255, 255, 255)), 1),
            rect, 17 * scale, 17 * scale);
        DrawText(dc, title, new Rect(rect.X + 10 * scale, rect.Y + 7 * scale,
            rect.Width - 20 * scale, 12 * scale), Color.FromRgb(220, 229, 245),
            8 * scale, true, TextAlignment.Left);
        DrawText(dc, value, new Rect(rect.X + 10 * scale, rect.Y + 22 * scale,
            rect.Width - 20 * scale, 25 * scale), Colors.White,
            18 * scale, true, TextAlignment.Left);
        DrawText(dc, subtitle, new Rect(rect.X + 10 * scale, rect.Y + 49 * scale,
            rect.Width - 20 * scale, 14 * scale), Color.FromRgb(224, 230, 242),
            8 * scale, false, TextAlignment.Left);
    }

    private static void DrawLockQuickAction(DrawingContext dc, Rect rect,
        string glyph, double scale)
    {
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(84, 12, 18, 30)),
            new Pen(new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), 1),
            new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2),
            rect.Width / 2, rect.Height / 2);
        DrawText(dc, glyph, rect, Colors.White, 22 * scale, true, TextAlignment.Center);
    }

    private static void DrawNotificationCard(
        DrawingContext dc, Rect rect, string title, string body, string time)
    {
        PreviewOSLiquidGlass.DrawPanel(dc, rect, 18, 0.9);
        DrawText(dc, title, new Rect(rect.X + 14, rect.Y + 12,
            rect.Width - 70, 20), Colors.White, 12, true, TextAlignment.Left);
        DrawText(dc, time, new Rect(rect.Right - 62, rect.Y + 12,
            48, 18), Color.FromRgb(195, 204, 221), 9, false, TextAlignment.Right);
        DrawText(dc, body, new Rect(rect.X + 14, rect.Y + 40,
            rect.Width - 28, rect.Height - 48), Color.FromRgb(231, 235, 244),
            11, false, TextAlignment.Left);
    }

    public static bool IsPreviewLaunchTarget(double normalizedX, double normalizedY)
    {
        var topGridIcon = normalizedX is >= 0.045 and <= 0.235 &&
                          normalizedY is >= 0.31 and <= 0.42;
        var dockPreviewIcon = normalizedX is >= 0.075 and <= 0.27 &&
                             normalizedY >= 0.84;
        return topGridIcon || dockPreviewIcon;
    }

    public static bool TryHitControlCenterToggle(
        double normalizedX,
        double normalizedY,
        out string control)
    {
        control = string.Empty;
        if (normalizedY is >= 0.10 and <= 0.19)
            control = normalizedX < 0.5 ? "wifi" : "bluetooth";
        else if (normalizedY is >= 0.20 and <= 0.29)
            control = normalizedX < 0.5 ? "airplane" : "focus";
        else if (normalizedY is >= 0.32 and <= 0.39)
            control = normalizedX < 0.5 ? "flashlight" : "notifications";
        else
            return false;
        return true;
    }

    private static void DrawAppIcon(
        DrawingContext dc, Rect rect, string glyph, Color color, double scale, bool highlighted)
    {
        var stops = new GradientStopCollection
        {
            new(Color.FromArgb(255, (byte)Math.Min(255, color.R + 36),
                (byte)Math.Min(255, color.G + 36), (byte)Math.Min(255, color.B + 36)), 0),
            new(color, 1)
        };
        var brush = new LinearGradientBrush(stops, 35);
        dc.DrawRoundedRectangle(brush,
            new Pen(new SolidColorBrush(Color.FromArgb(48, 0, 0, 0)), 1),
            rect, 13 * scale, 13 * scale);
        DrawText(dc, glyph, rect, Colors.White,
            glyph.Length > 1 ? 17 * scale : 26 * scale, true, TextAlignment.Center);
        PreviewOSLiquidGlass.DrawIconHighlight(dc, rect, 13 * scale);
        if (highlighted)
            dc.DrawRoundedRectangle(null,
                new Pen(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 1.2 * scale),
                new Rect(rect.X - 2 * scale, rect.Y - 2 * scale,
                    rect.Width + 4 * scale, rect.Height + 4 * scale), 15 * scale, 15 * scale);
    }

    private static void DrawToggleTile(
        DrawingContext dc, Rect rect, string title, string glyph, bool enabled, double scale)
    {
        var top = enabled
            ? Color.FromArgb(242, 28, 139, 255)
            : Color.FromArgb(178, 78, 91, 113);
        var bottom = enabled
            ? Color.FromArgb(224, 0, 91, 210)
            : Color.FromArgb(150, 43, 53, 72);
        var gradient = new LinearGradientBrush(top, bottom, 90);
        var border = new Pen(new SolidColorBrush(enabled
            ? Color.FromArgb(115, 190, 229, 255)
            : Color.FromArgb(75, 231, 238, 250)), 0.9 * scale);

        dc.DrawRoundedRectangle(gradient, border, rect, 19 * scale, 19 * scale);
        PreviewOSLiquidGlass.DrawIconHighlight(dc, rect, 19 * scale);

        var iconRect = new Rect(rect.X + 12 * scale, rect.Y + 10 * scale,
            35 * scale, 35 * scale);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(enabled ? (byte)62 : (byte)48,
            255, 255, 255)), null,
            new Point(iconRect.X + iconRect.Width / 2, iconRect.Y + iconRect.Height / 2),
            20 * scale, 20 * scale);
        DrawText(dc, glyph, iconRect, Colors.White, 21 * scale, true, TextAlignment.Center);

        DrawText(dc, title, new Rect(rect.X + 13 * scale, rect.Bottom - 29 * scale,
            rect.Width - 54 * scale, 17 * scale), Colors.White, 10.5 * scale, true,
            TextAlignment.Left);

        var statusText = enabled ? "オン" : "オフ";
        var statusWidth = 34 * scale;
        var statusRect = new Rect(rect.Right - statusWidth - 10 * scale,
            rect.Bottom - 29 * scale, statusWidth, 17 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(62, 255, 255, 255)),
            null, statusRect, 8 * scale, 8 * scale);
        DrawText(dc, statusText, statusRect, Color.FromRgb(242, 247, 255),
            8.5 * scale, true, TextAlignment.Center);

        var indicator = new Rect(rect.Right - 13 * scale, rect.Y + 12 * scale,
            5 * scale, 5 * scale);
        dc.DrawEllipse(new SolidColorBrush(enabled
            ? Color.FromRgb(176, 255, 218)
            : Color.FromArgb(125, 218, 225, 238)),
            null, new Point(indicator.X + indicator.Width / 2,
                indicator.Y + indicator.Height / 2), 3.2 * scale, 3.2 * scale);
    }

    private static void DrawSliderTile(
        DrawingContext dc, Rect rect, string title, double value, double scale, string glyph)
    {
        PreviewOSLiquidGlass.DrawPanel(dc, rect, 17 * scale, 0.95);
        DrawText(dc, glyph, new Rect(rect.X + 12 * scale, rect.Y + 8 * scale,
            25 * scale, 28 * scale), Colors.White, 18 * scale, true, TextAlignment.Center);
        DrawText(dc, title, new Rect(rect.X + 46 * scale, rect.Y + 8 * scale,
            rect.Width - 58 * scale, 17 * scale), Colors.White, 10 * scale, true,
            TextAlignment.Left);
        var track = new Rect(rect.X + 46 * scale, rect.Y + 31 * scale,
            rect.Width - 60 * scale, 5 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
            null, track, 3 * scale, 3 * scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(255, 255, 255)),
            null, new Rect(track.X, track.Y, track.Width * Math.Clamp(value, 0, 1), track.Height),
            3 * scale, 3 * scale);
    }

    private static void DrawText(
        DrawingContext dc, string text, Rect rect, Color color, double size, bool bold,
        TextAlignment alignment)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 0 || rect.Height <= 0) return;
        var formatted = new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            Math.Max(7, size), new SolidColorBrush(color), 1.0)
        {
            MaxTextWidth = Math.Max(1, rect.Width),
            MaxTextHeight = Math.Max(1, rect.Height),
            TextAlignment = alignment,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(formatted, new Point(rect.X, rect.Y +
            Math.Max(0, (rect.Height - formatted.Height) / 2)));
    }
}
