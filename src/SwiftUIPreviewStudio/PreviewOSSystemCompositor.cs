namespace SwiftUIPreviewStudio;

internal enum PreviewOSSystemSurface
{
    AppPreview,
    HomeScreen,
    LockScreen,
    NotificationCenter,
    ControlCenter,
    AppSwitcher,
    SystemApp
}

internal sealed record PreviewOSSystemFrame(
    PreviewOSRect Screen,
    PreviewOSRect StatusBar,
    PreviewOSRect DynamicIsland,
    PreviewOSRect AppViewport,
    PreviewOSRect HomeIndicator,
    PreviewOSRect BottomGestureRegion);

internal sealed record PreviewOSSystemSnapshot(
    PreviewOSSystemSurface Surface,
    string ActiveAppName,
    string TimeText,
    string DateText,
    int BatteryPercent,
    bool WifiEnabled,
    bool BluetoothEnabled,
    bool AirplaneModeEnabled,
    bool FocusEnabled,
    bool FlashlightEnabled,
    double Brightness,
    double Volume,
    long Revision,
    double TransitionProgress);

internal sealed record PreviewOSSystemEvent(
    string Kind,
    string Message,
    DateTimeOffset Timestamp,
    long Revision);

internal sealed record PreviewOSTransition(
    PreviewOSSystemSurface From,
    PreviewOSSystemSurface To,
    TimeSpan Duration,
    DateTimeOffset StartedAt);

/// <summary>
/// Coordinates the preview device's operating-system shell independently from
/// app content. It is a preview compositor/state model, not Apple's iOS.
/// </summary>
internal sealed class PreviewOSSystemCompositor
{
    private const int MaximumHistory = 96;
    private readonly List<PreviewOSSystemEvent> _history = new();
    private PreviewOSTransition? _transition;
    private DateTimeOffset _lastTransitionTime = DateTimeOffset.UtcNow;

    public PreviewOSSystemCompositor(PreviewOSDeviceProfile device)
    {
        Device = device ?? throw new ArgumentNullException(nameof(device));
    }

    public PreviewOSDeviceProfile Device { get; }
    public PreviewOSSystemSurface Surface { get; private set; } = PreviewOSSystemSurface.AppPreview;
    public string ActiveAppName { get; private set; } = "Preview Studio";
    public int BatteryPercent { get; private set; } = 86;
    public bool WifiEnabled { get; private set; } = true;
    public bool BluetoothEnabled { get; private set; } = true;
    public bool AirplaneModeEnabled { get; private set; }
    public bool FocusEnabled { get; private set; }
    public bool FlashlightEnabled { get; private set; }
    public double Brightness { get; private set; } = 0.82;
    public double Volume { get; private set; } = 0.58;
    public long Revision { get; private set; }
    public IReadOnlyList<PreviewOSSystemEvent> History => _history;
    public bool IsAppVisible => Surface == PreviewOSSystemSurface.AppPreview;

    public event Action<PreviewOSSystemSnapshot>? StateChanged;

    public PreviewOSSystemFrame GetFrame()
    {
        var width = Device.WidthPoints;
        var height = Device.HeightPoints;
        var safe = Device.SafeArea;
        return new PreviewOSSystemFrame(
            new PreviewOSRect(0, 0, width, height),
            new PreviewOSRect(0, 0, width, safe.Top),
            new PreviewOSRect((width - 126) / 2, 11, 126, 36),
            new PreviewOSRect(safe.Left, safe.Top,
                Math.Max(0, width - safe.Left - safe.Right),
                Math.Max(0, height - safe.Top - safe.Bottom)),
            new PreviewOSRect((width - 108) / 2, height - Math.Max(18, safe.Bottom - 11), 108, 5),
            new PreviewOSRect(0, Math.Max(0, height - 14), width, 14));
    }

    public PreviewOSSystemSnapshot Snapshot(DateTimeOffset? now = null)
    {
        var local = now ?? DateTimeOffset.Now;
        var transitionProgress = GetTransitionProgress(local);
        return new PreviewOSSystemSnapshot(
            Surface,
            ActiveAppName,
            local.ToString("H:mm", System.Globalization.CultureInfo.InvariantCulture),
            local.ToString("M月d日 (ddd)", System.Globalization.CultureInfo.GetCultureInfo("ja-JP")),
            BatteryPercent,
            WifiEnabled,
            BluetoothEnabled,
            AirplaneModeEnabled,
            FocusEnabled,
            FlashlightEnabled,
            Brightness,
            Volume,
            Revision,
            transitionProgress);
    }

    public bool HandleGesture(PreviewOSInputEvent input)
    {
        if (input.Phase != PreviewOSPointerPhase.Ended) return false;
        var startX = Math.Clamp(input.NormalizedX - input.DeltaX, 0, 1);
        var startY = Math.Clamp(input.NormalizedY - input.DeltaY, 0, 1);

        if (Surface == PreviewOSSystemSurface.LockScreen)
        {
            if (input.Gesture is PreviewOSGesture.Tap or PreviewOSGesture.Swipe)
            {
                Unlock();
                return true;
            }
            return false;
        }

        if (input.Gesture == PreviewOSGesture.Swipe && startY <= 0.045 && input.DeltaY >= 0.10)
        {
            if (startX >= 0.72) ShowControlCenter();
            else ShowNotificationCenter();
            return true;
        }

        if (input.Gesture == PreviewOSGesture.Swipe && startY >= 0.94 && input.DeltaY <= -0.10)
        {
            if (input.Duration >= TimeSpan.FromMilliseconds(420))
                ShowAppSwitcher();
            else
                ShowHome();
            return true;
        }

        if (Surface == PreviewOSSystemSurface.NotificationCenter &&
            input.Gesture == PreviewOSGesture.Swipe && input.DeltaY <= -0.10)
        {
            DismissSystemOverlay();
            return true;
        }

        if (Surface == PreviewOSSystemSurface.ControlCenter &&
            input.Gesture == PreviewOSGesture.Swipe && input.DeltaY >= 0.10)
        {
            DismissSystemOverlay();
            return true;
        }

        return false;
    }

    public void ShowHome()
    {
        TransitionTo(PreviewOSSystemSurface.HomeScreen, "Home screen opened", 320);
    }

    public void ShowLockScreen()
    {
        TransitionTo(PreviewOSSystemSurface.LockScreen, "Device locked", 260);
    }

    public void Unlock()
    {
        if (Surface != PreviewOSSystemSurface.LockScreen) return;
        TransitionTo(PreviewOSSystemSurface.AppPreview, "Device unlocked", 280);
    }

    public void ReturnToPreviewApp()
    {
        ActiveAppName = "Preview Studio";
        TransitionTo(PreviewOSSystemSurface.AppPreview, "Preview app activated", 260);
    }

    public void LaunchSystemApp(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        ActiveAppName = name.Trim();
        TransitionTo(PreviewOSSystemSurface.SystemApp, $"{ActiveAppName} opened", 260);
    }

    public void ShowNotificationCenter()
        => TransitionTo(PreviewOSSystemSurface.NotificationCenter, "Notification Center opened", 240);

    public void ShowControlCenter()
        => TransitionTo(PreviewOSSystemSurface.ControlCenter, "Control Center opened", 240);

    public void ShowAppSwitcher()
        => TransitionTo(PreviewOSSystemSurface.AppSwitcher, "App Switcher opened", 300);

    public void DismissSystemOverlay()
    {
        if (Surface is not (PreviewOSSystemSurface.NotificationCenter or
            PreviewOSSystemSurface.ControlCenter or PreviewOSSystemSurface.AppSwitcher))
            return;
        TransitionTo(PreviewOSSystemSurface.AppPreview, "System overlay dismissed", 220);
    }

    public void ToggleWifi()
    {
        WifiEnabled = !WifiEnabled;
        if (WifiEnabled) AirplaneModeEnabled = false;
        Changed("wifi.changed", WifiEnabled ? "Wi-Fi enabled" : "Wi-Fi disabled");
    }

    public void ToggleBluetooth()
    {
        BluetoothEnabled = !BluetoothEnabled;
        Changed("bluetooth.changed", BluetoothEnabled ? "Bluetooth enabled" : "Bluetooth disabled");
    }

    public void ToggleAirplaneMode()
    {
        AirplaneModeEnabled = !AirplaneModeEnabled;
        if (AirplaneModeEnabled) WifiEnabled = false;
        Changed("airplane.changed", AirplaneModeEnabled ? "Airplane mode enabled" : "Airplane mode disabled");
    }

    public void ToggleFocus()
    {
        FocusEnabled = !FocusEnabled;
        Changed("focus.changed", FocusEnabled ? "Focus enabled" : "Focus disabled");
    }

    public void ToggleFlashlight()
    {
        FlashlightEnabled = !FlashlightEnabled;
        Changed("flashlight.changed", FlashlightEnabled ? "Flashlight enabled" : "Flashlight disabled");
    }

    public void SetBrightness(double value)
    {
        var next = Math.Clamp(double.IsFinite(value) ? value : Brightness, 0.05, 1);
        if (Math.Abs(next - Brightness) < 0.005) return;
        Brightness = next;
        Changed("brightness.changed", $"Brightness {Brightness:P0}");
    }

    public void SetVolume(double value)
    {
        var next = Math.Clamp(double.IsFinite(value) ? value : Volume, 0, 1);
        if (Math.Abs(next - Volume) < 0.005) return;
        Volume = next;
        Changed("volume.changed", $"Volume {Volume:P0}");
    }

    public void SetBatteryPercent(int value)
    {
        var next = Math.Clamp(value, 0, 100);
        if (next == BatteryPercent) return;
        BatteryPercent = next;
        Changed("battery.changed", $"Battery {BatteryPercent}%");
    }

    public double AdvanceAnimation(TimeSpan elapsed)
    {
        if (_transition is null) return 1;
        _lastTransitionTime += elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        return GetTransitionProgress(_lastTransitionTime);
    }

    private double GetTransitionProgress(DateTimeOffset now)
    {
        if (_transition is null) return 1;
        var duration = Math.Max(1, _transition.Duration.TotalMilliseconds);
        var progress = Math.Clamp((now - _transition.StartedAt).TotalMilliseconds / duration, 0, 1);
        if (progress >= 1) _transition = null;
        // Cubic ease-out, deliberately deterministic for screenshot tests.
        return 1 - Math.Pow(1 - progress, 3);
    }

    private void TransitionTo(PreviewOSSystemSurface next, string message, int durationMilliseconds)
    {
        if (Surface == next) return;
        var previous = Surface;
        Surface = next;
        _transition = new PreviewOSTransition(previous, next,
            TimeSpan.FromMilliseconds(durationMilliseconds), DateTimeOffset.UtcNow);
        _lastTransitionTime = _transition.StartedAt;
        Changed("surface.changed", message);
    }

    private void Changed(string kind, string message)
    {
        Revision++;
        _history.Add(new PreviewOSSystemEvent(kind, message, DateTimeOffset.Now, Revision));
        if (_history.Count > MaximumHistory)
            _history.RemoveRange(0, _history.Count - MaximumHistory);
        StateChanged?.Invoke(Snapshot());
    }
}
