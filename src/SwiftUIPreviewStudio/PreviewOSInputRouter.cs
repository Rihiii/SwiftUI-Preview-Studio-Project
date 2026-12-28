namespace SwiftUIPreviewStudio;

internal enum PreviewOSPointerPhase
{
    Began,
    Moved,
    Ended,
    Cancelled
}

internal enum PreviewOSGesture
{
    None,
    Tap,
    Swipe,
    LongPress
}

internal sealed record PreviewOSInputEvent(
    int PointerId,
    PreviewOSPointerPhase Phase,
    PreviewOSGesture Gesture,
    double NormalizedX,
    double NormalizedY,
    double DeltaX,
    double DeltaY,
    TimeSpan Duration);

/// <summary>
/// Converts host pointer coordinates into device-relative touch events.
/// Mouse and touchscreens share the same normalized coordinate contract.
/// </summary>
internal sealed class PreviewOSInputRouter
{
    private sealed record ActivePointer(
        double StartX,
        double StartY,
        double LastX,
        double LastY,
        double Width,
        double Height,
        DateTimeOffset StartedAt);

    private readonly Dictionary<int, ActivePointer> _active = new();

    public event Action<PreviewOSInputEvent>? Routed;

    public bool PointerDown(int pointerId, double x, double y, double width, double height, DateTimeOffset timestamp)
    {
        if (!ValidDimensions(width, height) || _active.ContainsKey(pointerId)) return false;
        var nx = Clamp(x / width);
        var ny = Clamp(y / height);
        _active[pointerId] = new ActivePointer(nx, ny, nx, ny, width, height, timestamp);
        Routed?.Invoke(new PreviewOSInputEvent(pointerId, PreviewOSPointerPhase.Began,
            PreviewOSGesture.None, nx, ny, 0, 0, TimeSpan.Zero));
        return true;
    }

    public bool PointerMove(int pointerId, double x, double y, DateTimeOffset timestamp)
    {
        if (!_active.TryGetValue(pointerId, out var active)) return false;
        var nx = Clamp(x / active.Width);
        var ny = Clamp(y / active.Height);
        var next = active with { LastX = nx, LastY = ny };
        _active[pointerId] = next;
        Routed?.Invoke(new PreviewOSInputEvent(pointerId, PreviewOSPointerPhase.Moved,
            PreviewOSGesture.None, nx, ny, nx - active.StartX, ny - active.StartY,
            timestamp - active.StartedAt));
        return true;
    }

    public bool PointerUp(int pointerId, double x, double y, DateTimeOffset timestamp)
    {
        if (!_active.Remove(pointerId, out var active)) return false;
        var nx = Clamp(x / active.Width);
        var ny = Clamp(y / active.Height);
        var dx = nx - active.StartX;
        var dy = ny - active.StartY;
        var duration = timestamp - active.StartedAt;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var gesture = duration >= TimeSpan.FromMilliseconds(500) && distance < 0.035
            ? PreviewOSGesture.LongPress
            : distance >= 0.04
                ? PreviewOSGesture.Swipe
                : PreviewOSGesture.Tap;

        Routed?.Invoke(new PreviewOSInputEvent(pointerId, PreviewOSPointerPhase.Ended,
            gesture, nx, ny, dx, dy, duration));
        return true;
    }

    public bool PointerCancel(int pointerId, DateTimeOffset timestamp)
    {
        if (!_active.Remove(pointerId, out var active)) return false;
        Routed?.Invoke(new PreviewOSInputEvent(pointerId, PreviewOSPointerPhase.Cancelled,
            PreviewOSGesture.None, active.LastX, active.LastY,
            active.LastX - active.StartX, active.LastY - active.StartY,
            timestamp - active.StartedAt));
        return true;
    }

    public void CancelAll(DateTimeOffset timestamp)
    {
        foreach (var pointerId in _active.Keys.ToArray())
            PointerCancel(pointerId, timestamp);
    }

    private static bool ValidDimensions(double width, double height)
        => double.IsFinite(width) && double.IsFinite(height) && width > 0 && height > 0;

    private static double Clamp(double value) => Math.Clamp(value, 0, 1);
}
