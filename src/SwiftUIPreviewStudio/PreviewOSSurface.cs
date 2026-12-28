using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SwiftUIPreviewStudio;

/// <summary>
/// Single-surface PreviewOS renderer. SwiftUI preview nodes are painted into one
/// drawing surface instead of being translated into one WPF control per View.
/// All geometry comes from the PreviewOS logical-point layout snapshot.
/// </summary>
public sealed class PreviewOSSurface : FrameworkElement
{
    private PreviewOSLayoutSnapshot? _snapshot;
    private PreviewOSRuntime? _runtime;
    private readonly PreviewOSSystemCompositor _systemCompositor = new();
    private readonly DispatcherTimer _liveRefreshTimer;
    private Action<UiNode>? _actionInvoked;
    private UiNode? _pressedTarget;
    private UiNode? _focusedInput;
    private double _scaleX = 1;
    private double _scaleY = 1;
    public bool PrefersLightContent { get; set; }
    private Brush _background = Brushes.White;

    public Brush Background
    {
        get => _background;
        set
        {
            _background = value ?? Brushes.Transparent;
            InvalidateVisual();
        }
    }

    public PreviewOSSurface()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = Cursors.Arrow;
        Background = Brushes.White;
        SnapsToDevicePixels = true;
        _liveRefreshTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _liveRefreshTimer.Tick += (_, _) =>
        {
            if (_runtime?.DisplayMode == PreviewOSDisplayMode.SystemApp &&
                _runtime.ActiveSystemAppName == "Clock" && _runtime.SystemApps.StopwatchRunning)
                InvalidateVisual();
            else
                _liveRefreshTimer.Stop();
        };
        Unloaded += (_, _) => _liveRefreshTimer.Stop();
    }

    internal void SetRuntime(PreviewOSRuntime runtime)
    {
        if (_runtime is not null)
            _runtime.SceneInvalidated -= OnRuntimeSceneInvalidated;
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _runtime.SceneInvalidated += OnRuntimeSceneInvalidated;
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = new TranslateTransform();
        InvalidateVisual();
    }

    private void OnRuntimeSceneInvalidated()
    {
        if (_runtime?.DisplayMode == PreviewOSDisplayMode.SystemApp &&
            _runtime.ActiveSystemAppName == "Clock" && _runtime.SystemApps.StopwatchRunning)
        {
            if (!_liveRefreshTimer.IsEnabled) _liveRefreshTimer.Start();
        }
        else _liveRefreshTimer.Stop();
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(OnRuntimeSceneInvalidated));
            return;
        }

        // Short, restrained spring-like transition for system surfaces and state updates.
        var duration = TimeSpan.FromMilliseconds(210);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0.84, 1.0, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        if (RenderTransform is TranslateTransform translate)
            translate.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(12, 0, duration)
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        InvalidateVisual();
    }

    internal void SetScene(PreviewOSLayoutSnapshot? snapshot, Action<UiNode>? actionInvoked = null)
    {
        _snapshot = snapshot;
        _actionInvoked = actionInvoked;
        _pressedTarget = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        drawingContext.DrawRectangle(Background ?? Brushes.White, null, bounds);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var logicalWidth = _runtime?.Device.WidthPoints ?? 402;
        var logicalHeight = _runtime?.Device.HeightPoints ?? 874;
        _scaleX = ActualWidth / Math.Max(1, logicalWidth);
        _scaleY = ActualHeight / Math.Max(1, logicalHeight);
        drawingContext.PushClip(new RectangleGeometry(bounds));

        switch (_runtime?.DisplayMode ?? PreviewOSDisplayMode.App)
        {
            case PreviewOSDisplayMode.HomeScreen:
                _systemCompositor.DrawHomeScreen(drawingContext, ActualWidth, ActualHeight, _runtime!);
                break;

            case PreviewOSDisplayMode.ControlCenter:
                if (_runtime is not null)
                {
                    if (_snapshot is not null)
                        RenderNode(drawingContext, _snapshot.Root, null);
                    _systemCompositor.DrawControlCenter(
                        drawingContext, ActualWidth, ActualHeight, _runtime);
                }
                break;

            case PreviewOSDisplayMode.LockScreen:
                _systemCompositor.DrawLockScreen(drawingContext, ActualWidth, ActualHeight, _runtime!);
                break;

            case PreviewOSDisplayMode.NotificationCenter:
                _systemCompositor.DrawNotificationCenter(
                    drawingContext, ActualWidth, ActualHeight);
                break;

            case PreviewOSDisplayMode.AppSwitcher:
                _systemCompositor.DrawAppSwitcher(
                    drawingContext, ActualWidth, ActualHeight, _runtime!);
                break;

            case PreviewOSDisplayMode.SystemApp:
                if (_runtime is not null)
                    _systemCompositor.DrawSystemApp(
                        drawingContext, ActualWidth, ActualHeight, _runtime);
                break;

            default:
                if (_snapshot is not null)
                    RenderNode(drawingContext, _snapshot.Root, null);
                break;
        }

        if (_runtime is not null)
            _systemCompositor.DrawSystemChrome(
                drawingContext, ActualWidth, ActualHeight, _runtime, PrefersLightContent);

        drawingContext.Pop();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        _pressedTarget = _runtime?.DisplayMode == PreviewOSDisplayMode.App
            ? FindInteractiveTarget(_snapshot?.Root, e.GetPosition(this))
            : null;

        if (_pressedTarget?.Type is "TextField" or "SecureField" or "TextEditor")
            _focusedInput = _pressedTarget;
        else if (_pressedTarget is not null)
            _focusedInput = null;
        else
            _focusedInput = null;

        if (_pressedTarget is not null)
        {
            Cursor = _pressedTarget.Type is "Button" or "Toggle" or "Slider" or "Stepper" or "Picker"
                ? Cursors.Hand : Cursors.IBeam;
            e.Handled = true;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var pressed = _pressedTarget;
        _pressedTarget = null;
        Cursor = Cursors.Arrow;

        if (pressed is null || _runtime?.DisplayMode != PreviewOSDisplayMode.App)
            return;
        var point = e.GetPosition(this);
        var released = FindInteractiveTarget(_snapshot?.Root, point);
        if (!ReferenceEquals(pressed, released)) return;

        switch (pressed.Type)
        {
            case "Button":
                _actionInvoked?.Invoke(pressed);
                break;

            case "Toggle":
                if (pressed.BindingKey is not null)
                {
                    var isOn = pressed.StateStore?.TryGet(pressed.BindingKey, out var value) == true &&
                        value is bool enabled && enabled;
                    _runtime.SetBinding(pressed.StateStore, pressed.BindingKey, !isOn);
                }
                break;

            case "Slider":
                if (pressed.BindingKey is not null)
                {
                    var frame = ToViewRect(FindLayoutNode(_snapshot?.Root, pressed)?.Frame ??
                        default);
                    if (frame.Width > 0)
                    {
                        var ratio = Math.Clamp((point.X - frame.Left) / frame.Width, 0, 1);
                        var minimum = pressed.MinimumValue ?? 0;
                        var maximum = pressed.MaximumValue ?? 1;
                        var selected = minimum + (maximum - minimum) * ratio;
                        _runtime.SetBinding(pressed.StateStore, pressed.BindingKey, selected);
                    }
                }
                break;

            case "Stepper":
                if (pressed.BindingKey is not null &&
                    TryGetNumericBinding(pressed, out var current))
                {
                    var stepperFrame = ToViewRect(FindLayoutNode(_snapshot?.Root, pressed)?.Frame ??
                        default);
                    var direction = point.X < stepperFrame.Left + stepperFrame.Width / 2 ? -1 : 1;
                    var next = current + direction;
                    if (pressed.MinimumValue is double min) next = Math.Max(min, next);
                    if (pressed.MaximumValue is double max) next = Math.Min(max, next);
                    object stored = Math.Abs(next % 1) < 0.000001 ? (object)(int)next : next;
                    _runtime.SetBinding(pressed.StateStore, pressed.BindingKey, stored);
                }
                break;

            case "Picker":
                if (pressed.BindingKey is not null && pressed.Children.Count > 0)
                {
                    var currentValue = pressed.StateStore?.TryGet(pressed.BindingKey, out var selected) == true
                        ? Convert.ToString(selected) : null;
                    var values = pressed.Children.Select((child, index) =>
                        child.TagValue ?? child.Text ?? index.ToString(CultureInfo.InvariantCulture)).ToArray();
                    var currentIndex = Array.IndexOf(values, currentValue);
                    var nextIndex = (currentIndex + 1) % values.Length;
                    _runtime.SetBinding(pressed.StateStore, pressed.BindingKey,
                        pressed.Children[nextIndex].TagValue ?? values[nextIndex]);
                }
                break;
        }

        e.Handled = true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _pressedTarget = null;
            Cursor = _focusedInput is null ? Cursors.Arrow : Cursors.IBeam;
        }
    }

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (_runtime?.DisplayMode == PreviewOSDisplayMode.SystemApp &&
            _runtime.ActiveSystemAppName == "Notes")
        {
            if (!string.IsNullOrEmpty(e.Text)) _runtime.AppendNoteText(e.Text);
            e.Handled = true;
            return;
        }
        if (_runtime?.DisplayMode != PreviewOSDisplayMode.App ||
            _focusedInput?.BindingKey is not string key ||
            _focusedInput.Type is not ("TextField" or "SecureField" or "TextEditor") ||
            string.IsNullOrEmpty(e.Text))
            return;

        var current = _focusedInput.StateStore?.TryGet(key, out var value) == true
            ? Convert.ToString(value) ?? string.Empty : string.Empty;
        _runtime.SetBinding(_focusedInput.StateStore, key, current + e.Text);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_runtime?.DisplayMode == PreviewOSDisplayMode.SystemApp &&
            _runtime.ActiveSystemAppName == "Notes")
        {
            if (e.Key == Key.Back) _runtime.HandleNoteKey("Back");
            else if (e.Key == Key.Enter) _runtime.HandleNoteKey("Enter");
            return;
        }
        if (_runtime?.DisplayMode != PreviewOSDisplayMode.App ||
            _focusedInput?.BindingKey is not string key ||
            _focusedInput.Type is not ("TextField" or "SecureField" or "TextEditor"))
            return;

        var current = _focusedInput.StateStore?.TryGet(key, out var value) == true
            ? Convert.ToString(value) ?? string.Empty : string.Empty;
        if (e.Key == Key.Back && current.Length > 0)
        {
            _runtime.SetBinding(_focusedInput.StateStore, key, current[..^1]);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _focusedInput.Type == "TextEditor")
        {
            _runtime.SetBinding(_focusedInput.StateStore, key, current + Environment.NewLine);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _focusedInput = null;
            Cursor = Cursors.Arrow;
            e.Handled = true;
        }
    }

    private Rect ToViewRect(PreviewOSRect frame)
    {
        if (_snapshot is null) return Rect.Empty;
        var safe = _snapshot.SafeAreaFrame;
        return new Rect(
            frame.X * _scaleX,
            frame.Y * _scaleY,
            Math.Max(0, frame.Width * _scaleX),
            Math.Max(0, frame.Height * _scaleY));
    }

    private void RenderNode(DrawingContext dc, PreviewOSLayoutNode layoutNode, string? inheritedForeground)
    {
        var node = layoutNode.Source;
        var frame = ToViewRect(layoutNode.Frame);
        if (frame.IsEmpty || frame.Width <= 0 || frame.Height <= 0) return;

        if (node.BackgroundColor is not null)
            dc.DrawRoundedRectangle(ParseBrush(node.BackgroundColor), null, frame,
                node.CornerRadius.GetValueOrDefault(0) * Math.Min(_scaleX, _scaleY),
                node.CornerRadius.GetValueOrDefault(0) * Math.Min(_scaleX, _scaleY));

        var childForeground = node.IsGlass ? "#26364A" : inheritedForeground;

        if (node.IsGlass)
        {
            var glassStops = new GradientStopCollection
            {
                new(Color.FromArgb(205, 255, 255, 255), 0),
                new(Color.FromArgb(140, 222, 235, 250), 0.52),
                new(Color.FromArgb(190, 255, 255, 255), 1)
            };
            var glass = new LinearGradientBrush(glassStops, new Point(0, 0), new Point(0, 1));
            dc.DrawRoundedRectangle(glass,
                new Pen(new SolidColorBrush(Color.FromArgb(175, 255, 255, 255)), 1),
                frame, 18, 18);
        }

        switch (node.Type)
        {
            case "Text":
                DrawText(dc, node.StateStore?.ResolveText(node.Text) ?? node.Text,
                    frame, inheritedForeground ?? node.ForegroundColor ?? "#17191D",
                    node.FontSize ?? 16, node.IsBold, node.IsItalic, node.TextAlignment);
                break;

            case "Label":
                DrawText(dc, $"{Symbol(node.SystemImage)}  {node.Text}", frame,
                    inheritedForeground ?? node.ForegroundColor ?? "#252A32",
                    node.FontSize ?? 15, node.IsBold, node.IsItalic, node.TextAlignment);
                break;

            case "Button":
                var buttonFill = ParseBrush(node.BackgroundColor ?? "#087AFF");
                var buttonRadius = Math.Max(8, node.CornerRadius ?? 11) * Math.Min(_scaleX, _scaleY);
                dc.DrawRoundedRectangle(buttonFill,
                    new Pen(new SolidColorBrush(Color.FromArgb(45, 0, 0, 0)), 0.7),
                    frame, buttonRadius, buttonRadius);
                if (layoutNode.Children.Count == 0)
                {
                    DrawText(dc, node.StateStore?.ResolveText(node.Text) ?? node.Text, frame,
                        node.ForegroundColor ?? "#FFFFFF", node.FontSize ?? 15,
                        true, node.IsItalic, "center");
                }
                else
                {
                    foreach (var child in layoutNode.Children)
                        RenderNode(dc, child, node.ForegroundColor ?? "#FFFFFF");
                }
                break;

            case "Image":
                DrawText(dc, Symbol(node.SystemImage.Length > 0 ? node.SystemImage : node.Text),
                    frame, inheritedForeground ?? node.ForegroundColor ?? "#3978D6",
                    node.FontSize ?? 27, true, false, "center");
                break;

            case "LinearGradient":
            case "RadialGradient":
            case "AngularGradient":
                dc.DrawRectangle(CreateGradient(node), null, frame);
                break;

            case "Color":
                dc.DrawRectangle(ParseBrush(node.ForegroundColor ?? node.BackgroundColor ?? "#2874C8"),
                    null, frame);
                break;

            case "Circle":
            case "Ellipse":
                DrawShape(dc, frame, node, ellipse: true);
                break;

            case "Capsule":
            case "RoundedRectangle":
            case "UnevenRoundedRectangle":
                var radius = node.Type == "Capsule"
                    ? Math.Min(frame.Width, frame.Height) / 2
                    : (node.CornerRadius ?? 16) * Math.Min(_scaleX, _scaleY);
                dc.DrawRoundedRectangle(
                    ParseBrush(node.BackgroundColor ?? "#DCE7F7"),
                    CreateStroke(node), frame, radius, radius);
                break;

            case "Rectangle":
            case "Path":
                DrawShape(dc, frame, node, ellipse: false);
                break;

            case "Divider":
                var linePen = new Pen(ParseBrush(node.ForegroundColor ?? "#D7D9DE"),
                    Math.Max(1, _scaleY));
                dc.DrawLine(linePen, new Point(frame.Left, frame.Top + frame.Height / 2),
                    new Point(frame.Right, frame.Top + frame.Height / 2));
                break;

            case "Toggle":
                DrawToggle(dc, node, frame, inheritedForeground);
                break;

            case "Slider":
                DrawSlider(dc, node, frame);
                break;

            case "ProgressView":
            case "Gauge":
                DrawProgress(dc, node, frame);
                break;

            case "TextField":
            case "SecureField":
            case "Picker":
            case "DatePicker":
            case "Stepper":
            case "TextEditor":
                DrawInputPlaceholder(dc, node, frame);
                break;

            case "AsyncImage":
                dc.DrawRoundedRectangle(ParseBrush("#E7EBF1"), null, frame, 10, 10);
                DrawText(dc, "▧  " + (node.Text.Length > 0 ? node.Text : "Image preview"),
                    frame, "#667085", 13, false, false, "center");
                break;

            case "ContentUnavailableView":
                DrawText(dc, "▧  " + (node.Text.Length > 0 ? node.Text : "No Content"),
                    frame, "#667085", 17, true, false, "center");
                break;

            case "ShareLink":
            case "EditButton":
            case "Link":
                DrawText(dc, node.Text.Length > 0 ? node.Text : node.Type,
                    frame, inheritedForeground ?? "#087AFF", 14, true, false, "center");
                break;
        }

        var isButtonWithChildren = node.Type == "Button" && layoutNode.Children.Count > 0;
        if (!isButtonWithChildren)
        {
            if (node.Type == "ScrollView")
            {
                dc.PushClip(new RectangleGeometry(frame));
                foreach (var child in layoutNode.Children) RenderNode(dc, child, childForeground);
                dc.Pop();
            }
            else
            {
                foreach (var child in layoutNode.Children) RenderNode(dc, child, childForeground);
            }
        }
    }

    private void DrawText(
        DrawingContext dc,
        string text,
        Rect frame,
        string color,
        double fontSize,
        bool bold,
        bool italic,
        string alignment)
    {
        if (string.IsNullOrEmpty(text) || frame.Width <= 0 || frame.Height <= 0) return;
        color = ResolveForeground(color);
        var typeface = new Typeface(
            new FontFamily("Segoe UI"),
            italic ? FontStyles.Italic : FontStyles.Normal,
            bold ? FontWeights.SemiBold : FontWeights.Normal,
            FontStretches.Normal);
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            Math.Max(7, fontSize * _scaleY),
            ParseBrush(color),
            VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, frame.Width),
            MaxTextHeight = Math.Max(frame.Height, Math.Max(1, fontSize * _scaleY * 1.8)),
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment switch
            {
                "center" => TextAlignment.Center,
                "trailing" => TextAlignment.Right,
                _ => TextAlignment.Left
            }
        };
        dc.DrawText(formatted, new Point(frame.Left + 2, frame.Top + Math.Max(0, (frame.Height - formatted.Height) / 2)));
    }

    private string ResolveForeground(string color)
    {
        if (!PrefersLightContent) return color;
        return color.ToUpperInvariant() switch
        {
            "#17191D" or "#252A32" => "#F8FAFC",
            "#6B7280" or "#667085" => "#D0D5DD",
            _ => color
        };
    }

    private static Brush ParseBrush(string value)
    {
        try
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(value)!;
            brush.Freeze();
            return brush;
        }
        catch
        {
            return Brushes.Transparent;
        }
    }

    private static Pen? CreateStroke(UiNode node)
    {
        if (node.StrokeColor is null) return null;
        var pen = new Pen(ParseBrush(node.StrokeColor), Math.Max(0.5, node.StrokeWidth ?? 1));
        pen.Freeze();
        return pen;
    }

    private static void DrawShape(DrawingContext dc, Rect frame, UiNode node, bool ellipse)
    {
        var fill = ParseBrush(node.BackgroundColor ?? "#DCE7F7");
        var stroke = CreateStroke(node);
        if (ellipse) dc.DrawEllipse(fill, stroke, new Point(frame.Left + frame.Width / 2, frame.Top + frame.Height / 2), frame.Width / 2, frame.Height / 2);
        else dc.DrawRectangle(fill, stroke, frame);
    }

    private static Brush CreateGradient(UiNode node)
    {
        var colors = node.GradientColors.Count > 0
            ? node.GradientColors
            : new List<string> { "#5856D6", "#000000" };
        var stops = new GradientStopCollection();
        for (var index = 0; index < colors.Count; index++)
        {
            var offset = colors.Count <= 1 ? 0 : index / (double)(colors.Count - 1);
            var parsed = ((SolidColorBrush)ParseBrush(colors[index])).Color;
            stops.Add(new GradientStop(parsed, offset));
        }

        var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(0, 1));
        brush.Freeze();
        return brush;
    }

    private void DrawToggle(DrawingContext dc, UiNode node, Rect frame, string? foreground)
    {
        var isOn = node.BindingKey is not null &&
            node.StateStore?.TryGet(node.BindingKey, out var value) == true &&
            value is bool enabled && enabled;
        var track = new Rect(frame.Right - 48 * _scaleX, frame.Top + frame.Height / 2 - 12 * _scaleY,
            42 * _scaleX, 24 * _scaleY);
        dc.DrawRoundedRectangle(ParseBrush(isOn ? "#34C759" : "#AEB4BE"), null, track, 12, 12);
        var thumbX = isOn ? track.Right - 12 * _scaleX : track.Left + 12 * _scaleX;
        dc.DrawEllipse(Brushes.White, null, new Point(thumbX, track.Top + track.Height / 2),
            10 * _scaleX, 10 * _scaleY);
        DrawText(dc, node.Text, new Rect(frame.Left, frame.Top, Math.Max(0, frame.Width - 58 * _scaleX), frame.Height),
            foreground ?? "#252A32", 14, false, false, "leading");
    }

    private void DrawSlider(DrawingContext dc, UiNode node, Rect frame)
    {
        var value = 0.5;
        if (node.BindingKey is not null &&
            node.StateStore?.TryGet(node.BindingKey, out var stored) == true &&
            double.TryParse(Convert.ToString(stored, CultureInfo.InvariantCulture),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            value = parsed;

        var minimum = node.MinimumValue ?? 0;
        var maximum = node.MaximumValue ?? 1;
        var ratio = maximum <= minimum ? 0 : Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);
        var y = frame.Top + frame.Height / 2;
        var left = frame.Left + 6 * _scaleX;
        var right = frame.Right - 6 * _scaleX;
        dc.DrawLine(new Pen(ParseBrush("#CDD2DA"), 4 * _scaleY), new Point(left, y), new Point(right, y));
        dc.DrawLine(new Pen(ParseBrush("#087AFF"), 4 * _scaleY), new Point(left, y), new Point(left + (right - left) * ratio, y));
        dc.DrawEllipse(Brushes.White, new Pen(ParseBrush("#087AFF"), 2 * _scaleY),
            new Point(left + (right - left) * ratio, y), 8 * _scaleX, 8 * _scaleY);
    }

    private void DrawProgress(DrawingContext dc, UiNode node, Rect frame)
    {
        var ratio = 0.62;
        if (node.BindingKey is not null &&
            node.StateStore?.TryGet(node.BindingKey, out var stored) == true &&
            double.TryParse(Convert.ToString(stored, CultureInfo.InvariantCulture),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var value))
            ratio = node.Type == "ProgressView" && node.MaximumValue is double max && max > 0
                ? Math.Clamp(value / max, 0, 1) : Math.Clamp(value, 0, 1);

        var track = new Rect(frame.Left, frame.Top + frame.Height / 2 - 4 * _scaleY,
            frame.Width, 8 * _scaleY);
        dc.DrawRoundedRectangle(ParseBrush("#E5E7EB"), null, track, 4, 4);
        dc.DrawRoundedRectangle(ParseBrush("#087AFF"), null,
            new Rect(track.Left, track.Top, track.Width * ratio, track.Height), 4, 4);
    }

    private void DrawInputPlaceholder(DrawingContext dc, UiNode node, Rect frame)
    {
        var isText = node.Type is "TextField" or "SecureField" or "TextEditor";
        var fill = ParseBrush("#FFFFFF");
        dc.DrawRoundedRectangle(fill, new Pen(ParseBrush("#D4D8E0"), 1), frame, 8, 8);
        var value = node.BindingKey is not null &&
            node.StateStore?.TryGet(node.BindingKey, out var stored) == true
            ? Convert.ToString(stored) ?? node.Text
            : node.Text;
        if (node.Type == "SecureField" && value.Length > 0)
            value = new string('•', value.Length);
        if (string.IsNullOrWhiteSpace(value)) value = isText ? "Enter text…" : node.Type;
        DrawText(dc, value, new Rect(frame.Left + 10 * _scaleX, frame.Top + 4 * _scaleY,
                Math.Max(0, frame.Width - 20 * _scaleX), Math.Max(0, frame.Height - 8 * _scaleY)),
            "#667085", 13, false, false, "leading");
        if (ReferenceEquals(node, _focusedInput))
        {
            var caretX = frame.Left + Math.Min(frame.Width - 10 * _scaleX,
                16 * _scaleX + value.Length * 7 * _scaleX);
            dc.DrawLine(new Pen(ParseBrush("#087AFF"), Math.Max(1, _scaleX)),
                new Point(caretX, frame.Top + 9 * _scaleY),
                new Point(caretX, frame.Bottom - 9 * _scaleY));
        }
    }

    private UiNode? FindInteractiveTarget(PreviewOSLayoutNode? node, Point point)
    {
        if (node is null) return null;
        for (var index = node.Children.Count - 1; index >= 0; index--)
        {
            var nested = FindInteractiveTarget(node.Children[index], point);
            if (nested is not null) return nested;
        }

        if (node.Source.Type is not ("Button" or "Toggle" or "Slider" or "Stepper" or
            "Picker" or "TextField" or "SecureField" or "TextEditor"))
            return null;
        return ToViewRect(node.Frame).Contains(point) ? node.Source : null;
    }

    private static PreviewOSLayoutNode? FindLayoutNode(PreviewOSLayoutNode? node, UiNode source)
    {
        if (node is null) return null;
        if (ReferenceEquals(node.Source, source)) return node;
        foreach (var child in node.Children)
        {
            var found = FindLayoutNode(child, source);
            if (found is not null) return found;
        }
        return null;
    }

    private static bool TryGetNumericBinding(UiNode node, out double value)
    {
        value = 0;
        if (node.BindingKey is null ||
            node.StateStore?.TryGet(node.BindingKey, out var stored) != true)
            return false;
        return double.TryParse(Convert.ToString(stored, CultureInfo.InvariantCulture),
            NumberStyles.Any, CultureInfo.InvariantCulture, out value);
    }

    private static string Symbol(string name) => name switch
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
        "" => "✧",
        _ => name
    };
}
