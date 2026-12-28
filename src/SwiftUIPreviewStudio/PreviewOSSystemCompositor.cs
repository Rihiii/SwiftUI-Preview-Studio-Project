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
    public void DrawHomeScreen(DrawingContext dc, double width, double height)
    {
        var bounds = new Rect(0, 0, width, height);
        var background = new LinearGradientBrush(
            Color.FromRgb(20, 34, 66),
            Color.FromRgb(66, 74, 138),
            72);
        dc.DrawRectangle(background, null, bounds);

        var glow = new RadialGradientBrush
        {
            Center = new Point(0.78, 0.12),
            GradientOrigin = new Point(0.78, 0.12),
            RadiusX = 0.82,
            RadiusY = 0.56,
            MappingMode = BrushMappingMode.RelativeToBoundingBox
        };
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(145, 95, 177, 255), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 95, 177, 255), 1));
        dc.DrawRectangle(glow, null, bounds);

        var scale = Math.Max(0.72, Math.Min(width / 402d, height / 874d));
        var date = DateTime.Now.ToString("M月d日 dddd", CultureInfo.CurrentCulture);
        DrawText(dc, date, new Rect(22 * scale, 69 * scale, width - 44 * scale, 22 * scale),
            Color.FromRgb(244, 247, 255), 13 * scale, true, TextAlignment.Left);
        DrawText(dc, DateTime.Now.ToString("H:mm", CultureInfo.CurrentCulture),
            new Rect(20 * scale, 92 * scale, width - 40 * scale, 58 * scale),
            Colors.White, 46 * scale, false, TextAlignment.Left);

        var widget = new Rect(16 * scale, 178 * scale, width - 32 * scale, 91 * scale);
        var widgetBrush = new LinearGradientBrush(
            Color.FromArgb(205, 255, 255, 255),
            Color.FromArgb(90, 210, 224, 255), 35);
        dc.DrawRoundedRectangle(widgetBrush,
            new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 1),
            widget, 20 * scale, 20 * scale);
        DrawText(dc, "PREVIEWOS", new Rect(widget.X + 15 * scale, widget.Y + 11 * scale,
            widget.Width - 30 * scale, 16 * scale), Color.FromRgb(49, 62, 92),
            9 * scale, true, TextAlignment.Left);
        DrawText(dc, "Your SwiftUI workspace", new Rect(widget.X + 15 * scale,
            widget.Y + 31 * scale, widget.Width - 30 * scale, 24 * scale),
            Color.FromRgb(27, 38, 62), 17 * scale, true, TextAlignment.Left);
        DrawText(dc, "Tap Preview to return to your running app",
            new Rect(widget.X + 15 * scale, widget.Y + 59 * scale,
                widget.Width - 30 * scale, 17 * scale),
            Color.FromRgb(62, 75, 104), 9 * scale, false, TextAlignment.Left);

        var icons = new (string Title, string Glyph, Color Color)[]
        {
            ("Preview", "P", Color.FromRgb(0, 122, 255)),
            ("Calendar", "28", Color.FromRgb(255, 255, 255)),
            ("Photos", "✿", Color.FromRgb(255, 255, 255)),
            ("Settings", "⚙", Color.FromRgb(115, 125, 145)),
            ("Safari", "◉", Color.FromRgb(45, 150, 245)),
            ("Files", "▤", Color.FromRgb(74, 165, 245)),
            ("Music", "♫", Color.FromRgb(238, 78, 112)),
            ("Camera", "◉", Color.FromRgb(58, 64, 75))
        };
        var tile = 52 * scale;
        var columnGap = Math.Max(12 * scale, (width - 4 * tile - 42 * scale) / 3);
        var firstX = 21 * scale;
        var firstY = 292 * scale;
        for (var i = 0; i < icons.Length; i++)
        {
            var row = i / 4;
            var column = i % 4;
            var x = firstX + column * (tile + columnGap);
            var y = firstY + row * 98 * scale;
            DrawAppIcon(dc, new Rect(x, y, tile, tile), icons[i].Glyph, icons[i].Color, scale,
                i == 0);
            DrawText(dc, icons[i].Title, new Rect(x - 9 * scale, y + tile + 4 * scale,
                tile + 18 * scale, 16 * scale), Colors.White, 9.5 * scale, false,
                TextAlignment.Center);
        }

        var dock = new Rect(12 * scale, height - 102 * scale, width - 24 * scale, 69 * scale);
        dc.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromArgb(104, 238, 244, 255)),
            new Pen(new SolidColorBrush(Color.FromArgb(82, 255, 255, 255)), 1),
            dock, 23 * scale, 23 * scale);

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
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(166, 9, 15, 28)),
            null, new Rect(0, 0, width, height));

        var panel = new Rect(12 * scale, 12 * scale,
            width - 24 * scale, height - 24 * scale);
        var panelBrush = new LinearGradientBrush(
            Color.FromArgb(232, 47, 58, 79),
            Color.FromArgb(224, 27, 37, 58), 90);
        dc.DrawRoundedRectangle(panelBrush,
            new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), 1),
            panel, 28 * scale, 28 * scale);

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

        var sliderY = startY + tileHeight * 2 + gap * 2 + 24 * scale;
        DrawSliderTile(dc, new Rect(startX, sliderY, panel.Width - 38 * scale, 54 * scale),
            "Brightness", runtime.Brightness, scale, "☼");
        DrawSliderTile(dc, new Rect(startX, sliderY + 64 * scale,
            panel.Width - 38 * scale, 54 * scale),
            "Volume", runtime.Volume, scale, "◖");

        DrawText(dc, "Swipe up to return to Preview", new Rect(panel.X + 18 * scale,
            panel.Bottom - 35 * scale, panel.Width - 36 * scale, 18 * scale),
            Color.FromRgb(205, 213, 229), 10 * scale, false, TextAlignment.Center);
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
        DrawText(dc, "●  5G  ▰", new Rect(width - 88 * scale, 15 * scale,
            66 * scale, 22 * scale), foreground, 10 * scale, true, TextAlignment.Right);

        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(5, 6, 8)), null,
            new Rect((width - 104 * scale) / 2, 7 * scale, 104 * scale, 30 * scale),
            17 * scale, 17 * scale);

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
        var bottomInset = runtime.Device.SafeArea.Bottom * scale;
        var barHeight = TabBarHeight * scale;
        var bar = new Rect(0, height - bottomInset - barHeight, width, barHeight);
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(238, 250, 250, 252)), null, bar);
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(45, 40, 45, 55)), 1),
            new Point(0, bar.Top), new Point(width, bar.Top));

        for (var i = 0; i < tabs.Count; i++)
        {
            var selected = i == runtime.SelectedTabIndex;
            var cell = new Rect(i * width / tabs.Count, bar.Top, width / tabs.Count, bar.Height);
            var icon = tabs[i].IconName switch
            {
                "house" or "house.fill" => "⌂",
                "gear" or "gearshape" => "⚙",
                "heart" or "heart.fill" => "♥",
                "star" or "star.fill" => "★",
                "person" or "person.fill" => "●",
                "magnifyingglass" => "⌕",
                _ => "●"
            };
            var color = selected ? Color.FromRgb(0, 122, 255) : Color.FromRgb(110, 116, 126);
            DrawText(dc, icon, new Rect(cell.X, cell.Y + 5 * scale, cell.Width, 22 * scale),
                color, 18 * scale, true, TextAlignment.Center);
            DrawText(dc, string.IsNullOrWhiteSpace(tabs[i].TabTitle) ? $"Tab {i + 1}" : tabs[i].TabTitle,
                new Rect(cell.X + 2 * scale, cell.Y + 30 * scale, cell.Width - 4 * scale, 16 * scale),
                color, 9 * scale, selected, TextAlignment.Center);
        }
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
        if (highlighted)
            dc.DrawRoundedRectangle(null,
                new Pen(new SolidColorBrush(Color.FromArgb(125, 255, 255, 255)), 1),
                new Rect(rect.X - 2 * scale, rect.Y - 2 * scale,
                    rect.Width + 4 * scale, rect.Height + 4 * scale), 15 * scale, 15 * scale);
    }

    private static void DrawToggleTile(
        DrawingContext dc, Rect rect, string title, string glyph, bool enabled, double scale)
    {
        var fill = enabled
            ? Color.FromArgb(235, 0, 122, 255)
            : Color.FromArgb(150, 100, 111, 132);
        dc.DrawRoundedRectangle(new SolidColorBrush(fill), null, rect, 18 * scale, 18 * scale);
        DrawText(dc, glyph, new Rect(rect.X + 13 * scale, rect.Y + 10 * scale,
            32 * scale, 32 * scale), Colors.White, 22 * scale, true, TextAlignment.Center);
        DrawText(dc, title, new Rect(rect.X + 13 * scale, rect.Bottom - 25 * scale,
            rect.Width - 26 * scale, 17 * scale), Colors.White, 10 * scale, true,
            TextAlignment.Left);
    }

    private static void DrawSliderTile(
        DrawingContext dc, Rect rect, string title, double value, double scale, string glyph)
    {
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(125, 104, 116, 138)),
            null, rect, 17 * scale, 17 * scale);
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
