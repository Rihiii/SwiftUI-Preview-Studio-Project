using System.Windows;
using System.Windows.Media;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Reusable Liquid Glass-inspired drawing primitives for PreviewOS.
/// These are original WPF effects, not Apple's private rendering implementation.
/// </summary>
internal static class PreviewOSLiquidGlass
{
    public static void DrawWallpaper(DrawingContext dc, Rect bounds, bool lockScreen = false)
    {
        var baseStops = new GradientStopCollection
        {
            new(Color.FromRgb(7, 18, 43), 0),
            new(Color.FromRgb(28, 47, 91), 0.46),
            new(Color.FromRgb(72, 52, 121), 1)
        };
        dc.DrawRectangle(new LinearGradientBrush(baseStops, new Point(0, 0), new Point(0.92, 1)),
            null, bounds);

        DrawGlow(dc, new Point(bounds.Width * 0.78, bounds.Height * 0.19),
            bounds.Width * 0.66, Color.FromArgb(176, 89, 171, 255));
        DrawGlow(dc, new Point(bounds.Width * 0.18, bounds.Height * 0.72),
            bounds.Width * 0.78, Color.FromArgb(126, 139, 91, 255));
        DrawGlow(dc, new Point(bounds.Width * 0.82, bounds.Height * 0.82),
            bounds.Width * 0.58, Color.FromArgb(105, 38, 210, 204));

        var ribbon = new Rect(bounds.X - bounds.Width * 0.25,
            bounds.Y + bounds.Height * (lockScreen ? 0.38 : 0.45),
            bounds.Width * 1.5, bounds.Height * 0.34);
        dc.PushTransform(new RotateTransform(-17, bounds.Width / 2, bounds.Height / 2));
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255),
                Color.FromArgb(lockScreen ? (byte)54 : (byte)36, 174, 210, 255), 90),
            null, ribbon, ribbon.Height / 2, ribbon.Height / 2);
        dc.Pop();
    }

    public static void DrawPanel(DrawingContext dc, Rect rect, double radius, double strength = 1)
    {
        if (rect.Width <= 0 || rect.Height <= 0) return;
        var fill = new GradientStopCollection
        {
            new(Color.FromArgb((byte)(Math.Clamp(54 * strength, 0, 255)), 255, 255, 255), 0),
            new(Color.FromArgb((byte)(Math.Clamp(27 * strength, 0, 255)), 224, 238, 255), 0.48),
            new(Color.FromArgb((byte)(Math.Clamp(72 * strength, 0, 255)), 174, 197, 231), 1)
        };
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(fill, new Point(0, 0), new Point(0, 1)),
            new Pen(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)), 1),
            rect, radius, radius);

        var sheen = new Rect(rect.X + 1, rect.Y + 1,
            Math.Max(0, rect.Width - 2), Math.Max(2, rect.Height * 0.32));
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromArgb(45, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255), 90),
            null, sheen, Math.Max(1, radius - 1), Math.Max(1, radius - 1));
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)), 1),
            new Point(rect.Left + radius, rect.Top + 1),
            new Point(rect.Right - radius, rect.Top + 1));
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(48, 8, 16, 34)), 1),
            new Point(rect.Left + radius, rect.Bottom - 1),
            new Point(rect.Right - radius, rect.Bottom - 1));
    }

    public static void DrawIconHighlight(DrawingContext dc, Rect rect, double radius)
    {
        var top = new Rect(rect.X + 1, rect.Y + 1, Math.Max(0, rect.Width - 2),
            Math.Max(2, rect.Height * 0.43));
        dc.DrawRoundedRectangle(
            new LinearGradientBrush(Color.FromArgb(76, 255, 255, 255),
                Color.FromArgb(0, 255, 255, 255), 90),
            null, top, Math.Max(1, radius - 1), Math.Max(1, radius - 1));
        dc.DrawRoundedRectangle(null,
            new Pen(new SolidColorBrush(Color.FromArgb(115, 255, 255, 255)), 0.8),
            rect, radius, radius);
    }

    private static void DrawGlow(DrawingContext dc, Point center, double radius, Color color)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5,
            MappingMode = BrushMappingMode.RelativeToBoundingBox
        };
        brush.GradientStops.Add(new GradientStop(color, 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
        dc.DrawEllipse(brush, null, center, radius, radius);
    }
}
