using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SwiftUIPreviewStudio;

internal enum PreviewOSRuntimeState
{
    Stopped,
    Booting,
    Running,
    Paused,
    Faulted
}

internal enum PreviewOSDisplayMode
{
    App,
    HomeScreen,
    ControlCenter,
    LockScreen,
    NotificationCenter,
    AppSwitcher,
    SystemApp
}

internal sealed record PreviewOSSafeAreaInsets(double Top, double Right, double Bottom, double Left);

internal sealed record PreviewOSDeviceProfile(
    string Name,
    double WidthPoints,
    double HeightPoints,
    double Scale,
    PreviewOSSafeAreaInsets SafeArea,
    string Appearance)
{
    public static PreviewOSDeviceProfile IPhone17Pro { get; } = new(
        "iPhone 17 Pro",
        402,
        874,
        3,
        new PreviewOSSafeAreaInsets(62, 0, 34, 0),
        "light");
}

internal sealed record PreviewOSRuntimeStatus(
    PreviewOSRuntimeState State,
    long Revision,
    string Message,
    DateTimeOffset Timestamp);

internal sealed record PreviewOSRuntimeEvent(
    string Kind,
    string Message,
    DateTimeOffset Timestamp,
    long Revision);

/// <summary>
/// Preview-only operating-system runtime. It owns the emulated device lifecycle,
/// scene revision, restricted SwiftUI state updates, input routing and layout.
/// It does not boot Apple's iOS or execute arbitrary Swift machine code.
/// </summary>
internal sealed class PreviewOSRuntime
{
    private const int MaximumEventHistory = 128;
    private readonly List<PreviewOSRuntimeEvent> _events = new();
    private readonly PreviewOSLayoutEngine _layoutEngine = new();
    private readonly PreviewOSAppLifecycle _appLifecycle = new();
    private readonly PreviewOSSystemAppState _systemApps = new();
    private readonly string _settingsPath;
    private static readonly JsonSerializerOptions SettingsJsonOptions = new() { WriteIndented = true };

    public PreviewOSRuntime(PreviewOSDeviceProfile device, string? settingsPath = null)
    {
        Device = device ?? throw new ArgumentNullException(nameof(device));
        _settingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SwiftUI Preview Studio", "PreviewOS", "settings.json");
        LoadSystemSettings();
        Input = new PreviewOSInputRouter();
        Input.Routed += OnInputRouted;
    }

    public PreviewOSDeviceProfile Device { get; }
    public PreviewOSRuntimeState State { get; private set; } = PreviewOSRuntimeState.Stopped;
    public PreviewOSDisplayMode DisplayMode { get; private set; } = PreviewOSDisplayMode.App;
    public bool WifiEnabled { get; private set; } = true;
    public bool BluetoothEnabled { get; private set; } = true;
    public bool AirplaneModeEnabled { get; private set; }
    public bool FocusEnabled { get; private set; }
    public bool FlashlightEnabled { get; private set; }
    public bool NotificationsEnabled { get; private set; } = true;
    public int BatteryPercent { get; private set; } = 86;
    public int HomeScreenPage { get; private set; }
    public bool HomeScreenEditing { get; private set; }
    public int HomeScreenSelectedSlot { get; private set; } = -1;
    private readonly List<string[]> _homePages =
    [
        ["Preview", "Calendar", "Photos", "Settings", "Safari", "Files", "Music", "Camera"],
        ["Clock", "Calculator", "Notes", "Music", "Safari", "Files", "Photos", "Settings"]
    ];
    public IReadOnlyList<string> CurrentHomeScreenApps => _homePages[HomeScreenPage];
    public bool DynamicIslandExpanded { get; private set; }
    public bool MusicPlaying { get; private set; } = true;
    public int MusicTrackIndex { get; private set; }
    private static readonly string[] MusicTracks = ["Midnight City", "Afterglow", "Blue Horizon"];
    public string CurrentMusicTrack => MusicTracks[MusicTrackIndex];
    public string ActiveSystemAppName { get; private set; } = "Settings";
    public double Brightness { get; private set; } = 0.82;
    public double Volume { get; private set; } = 0.65;
    public UiNode? Root { get; private set; }
    public long Revision { get; private set; }
    public int SelectedTabIndex { get; private set; }
    public bool TabBarLensActive { get; private set; }
    public double TabBarLensX { get; private set; } = 0.5;
    public bool ControlCenterSliderActive { get; private set; }
    public string? ControlCenterDetail { get; private set; }
    public PreviewOSLayoutSnapshot? LastLayout { get; private set; }
    public PreviewOSInputRouter Input { get; }
    public IReadOnlyList<PreviewOSAppSession> AppSessions => _appLifecycle.Sessions;
    public PreviewOSAppSession? ForegroundApp => _appLifecycle.Foreground;
    public PreviewOSSystemAppState SystemApps => _systemApps;
    public IReadOnlyList<PreviewOSRuntimeEvent> Events => _events;

    private sealed record PersistedSystemSettings(
        bool WifiEnabled, bool BluetoothEnabled, bool AirplaneModeEnabled, bool FocusEnabled,
        bool FlashlightEnabled, bool NotificationsEnabled, double Brightness, double Volume,
        int HomeScreenPage = 0, string[][]? HomePages = null);

    private void LoadSystemSettings()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return;
            var saved = JsonSerializer.Deserialize<PersistedSystemSettings>(
                File.ReadAllText(_settingsPath), SettingsJsonOptions);
            if (saved is null) return;
            WifiEnabled = saved.WifiEnabled;
            BluetoothEnabled = saved.BluetoothEnabled;
            AirplaneModeEnabled = saved.AirplaneModeEnabled;
            FocusEnabled = saved.FocusEnabled;
            FlashlightEnabled = saved.FlashlightEnabled;
            NotificationsEnabled = saved.NotificationsEnabled;
            Brightness = Math.Clamp(saved.Brightness, 0.05, 1);
            Volume = Math.Clamp(saved.Volume, 0, 1);
            if (AirplaneModeEnabled) WifiEnabled = false;

            if (saved.HomePages is { Length: 2 } pages &&
                pages.All(page => page is { Length: 8 }) &&
                pages.SelectMany(page => page).All(name =>
                    _homePages.SelectMany(defaultPage => defaultPage)
                        .Contains(name, StringComparer.Ordinal)))
            {
                for (var page = 0; page < _homePages.Count; page++)
                    Array.Copy(pages[page], _homePages[page], _homePages[page].Length);
                HomeScreenPage = Math.Clamp(saved.HomeScreenPage, 0, _homePages.Count - 1);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A corrupt or unavailable preference file must never prevent the preview from starting.
        }
    }

    private void SaveSystemSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var saved = new PersistedSystemSettings(WifiEnabled, BluetoothEnabled,
                AirplaneModeEnabled, FocusEnabled, FlashlightEnabled, NotificationsEnabled,
                Brightness, Volume, HomeScreenPage,
                _homePages.Select(page => page.ToArray()).ToArray());
            var temporary = _settingsPath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(saved, SettingsJsonOptions));
            File.Move(temporary, _settingsPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddEvent("settings.persistence.failed", "Could not save PreviewOS preferences", Revision);
        }
    }

    public event Action<PreviewOSRuntimeStatus>? StatusChanged;
    public event Action? SceneInvalidated;

    public void LoadScene(UiNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        DisplayMode = PreviewOSDisplayMode.App;
        SelectedTabIndex = 0;
        Revision++;
        LastLayout = null;
        TransitionTo(PreviewOSRuntimeState.Booting, "Scene loaded");
        RefreshLayout();
        AddEvent("scene.loaded", "SwiftUI preview scene attached to PreviewOS", Revision);
    }

    public void Start()
    {
        if (Root is null)
            throw new InvalidOperationException("Load a preview scene before starting PreviewOS.");

        if (State == PreviewOSRuntimeState.Running) return;
        if (_appLifecycle.Foreground is null)
            _appLifecycle.Launch("preview-studio");
        TransitionTo(PreviewOSRuntimeState.Running, "PreviewOS is running");
        RefreshLayout();
        AddEvent("runtime.started", $"Booted {Device.Name} preview device", Revision);
    }

    public void Pause()
    {
        if (State != PreviewOSRuntimeState.Running) return;
        TransitionTo(PreviewOSRuntimeState.Paused, "Preview paused");
        AddEvent("runtime.paused", "Preview input and state changes are suspended", Revision);
    }

    public void Resume()
    {
        if (State != PreviewOSRuntimeState.Paused) return;
        TransitionTo(PreviewOSRuntimeState.Running, "Preview resumed");
        RefreshLayout();
        AddEvent("runtime.resumed", "Preview resumed", Revision);
    }

    public void Stop()
    {
        if (State == PreviewOSRuntimeState.Stopped && Root is null) return;
        Root = null;
        DisplayMode = PreviewOSDisplayMode.HomeScreen;
        LastLayout = null;
        Revision++;
        TransitionTo(PreviewOSRuntimeState.Stopped, "PreviewOS stopped");
        AddEvent("runtime.stopped", "Preview scene detached", Revision);
    }

    public PreviewOSLayoutSnapshot? RefreshLayout()
    {
        if (Root is null) return null;
        LastLayout = _layoutEngine.Layout(Root, Device, SelectedTabIndex);
        return LastLayout;
    }

    public bool SelectTab(int index)
    {
        if (State != PreviewOSRuntimeState.Running || Root?.Type != "TabView" ||
            index < 0 || index >= Root.Children.Count || index == SelectedTabIndex)
            return false;

        SelectedTabIndex = index;
        Revision++;
        RefreshLayout();
        AddEvent("tab.selected", $"Tab {index + 1} selected", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool InvokeAction(UiNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (State != PreviewOSRuntimeState.Running) return false;

        var changed = node.StateStore?.Execute(node.ActionStatements) == true;
        AddEvent("action.invoked", string.IsNullOrWhiteSpace(node.Text)
            ? $"Action invoked for {node.Type}"
            : $"Action invoked: {node.Text}", Revision);

        if (changed)
        {
            Revision++;
            RefreshLayout();
            AddEvent("state.changed", "Restricted preview state was updated", Revision);
            SceneInvalidated?.Invoke();
        }

        return changed;
    }

    public bool SetBinding(PreviewStateStore? store, string key, object? value)
    {
        if (State != PreviewOSRuntimeState.Running || store is null || string.IsNullOrWhiteSpace(key))
            return false;

        store.Set(key, value);
        Revision++;
        RefreshLayout();
        AddEvent("binding.changed", $"State binding '{key}' updated", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ShowHomeScreen()
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode == PreviewOSDisplayMode.HomeScreen)
            return false;
        _appLifecycle.ReturnHome();
        DisplayMode = PreviewOSDisplayMode.HomeScreen;
        DynamicIslandExpanded = false;
        AddEvent("system.home", "Returned to the PreviewOS home screen", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool BeginHomeScreenEditing(int slot)
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode != PreviewOSDisplayMode.HomeScreen ||
            slot < 0 || slot >= _homePages[HomeScreenPage].Length) return false;
        HomeScreenEditing = true;
        HomeScreenSelectedSlot = slot;
        AddEvent("home.edit.started", $"Editing Home Screen slot {slot}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool MoveHomeScreenApp(int fromSlot, int toSlot)
    {
        var apps = _homePages[HomeScreenPage];
        if (!HomeScreenEditing || fromSlot < 0 || toSlot < 0 ||
            fromSlot >= apps.Length || toSlot >= apps.Length || fromSlot == toSlot) return false;
        var item = apps[fromSlot];
        apps[fromSlot] = apps[toSlot];
        apps[toSlot] = item;
        HomeScreenSelectedSlot = toSlot;
        Revision++;
        SaveSystemSettings();
        AddEvent("home.app.reordered", $"{item} moved from slot {fromSlot} to {toSlot}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool EndHomeScreenEditing()
    {
        if (!HomeScreenEditing) return false;
        HomeScreenEditing = false;
        HomeScreenSelectedSlot = -1;
        AddEvent("home.edit.ended", "Home Screen editing finished", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ChangeHomeScreenPage(int delta)
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode != PreviewOSDisplayMode.HomeScreen)
            return false;
        if (HomeScreenEditing) EndHomeScreenEditing();
        var next = Math.Clamp(HomeScreenPage + Math.Sign(delta), 0, 1);
        if (next == HomeScreenPage) return false;
        HomeScreenPage = next;
        SaveSystemSettings();
        AddEvent("system.home.page.changed", $"Home screen page {next + 1}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ToggleDynamicIsland()
    {
        if (State != PreviewOSRuntimeState.Running) return false;
        DynamicIslandExpanded = !DynamicIslandExpanded;
        AddEvent("system.dynamic_island.toggled",
            DynamicIslandExpanded ? "Dynamic Island expanded" : "Dynamic Island collapsed", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ToggleMusicPlayback()
    {
        if (State != PreviewOSRuntimeState.Running) return false;
        MusicPlaying = !MusicPlaying;
        Revision++;
        AddEvent("media.playback.changed", MusicPlaying ? "Music playback started" : "Music playback paused", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ChangeMusicTrack(int delta)
    {
        if (State != PreviewOSRuntimeState.Running || delta == 0) return false;
        MusicTrackIndex = (MusicTrackIndex + Math.Sign(delta) + MusicTracks.Length) % MusicTracks.Length;
        MusicPlaying = true;
        Revision++;
        AddEvent("media.track.changed", $"Now playing {CurrentMusicTrack}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    private void HandleDynamicIslandTap(double x, double y)
    {
        if (!DynamicIslandExpanded)
        {
            ToggleDynamicIsland();
            return;
        }

        if (y is >= 0.10 and <= 0.18)
        {
            if (x < 0.44) ChangeMusicTrack(-1);
            else if (x > 0.56) ChangeMusicTrack(1);
            else ToggleMusicPlayback();
        }
        else
        {
            ToggleDynamicIsland();
        }
    }

    public bool LaunchPreview()
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode == PreviewOSDisplayMode.App)
            return false;
        _appLifecycle.Launch("preview-studio");
        DisplayMode = PreviewOSDisplayMode.App;
        ActiveSystemAppName = "Preview Studio";
        AddEvent("app.foreground", "SwiftUI preview app became active", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ShowLockScreen()
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode == PreviewOSDisplayMode.LockScreen)
            return false;
        DisplayMode = PreviewOSDisplayMode.LockScreen;
        AddEvent("system.locked", "Preview device locked", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool Unlock()
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode != PreviewOSDisplayMode.LockScreen)
            return false;
        DisplayMode = PreviewOSDisplayMode.App;
        AddEvent("system.unlocked", "Preview device unlocked", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ShowNotificationCenter()
    {
        if (State != PreviewOSRuntimeState.Running || !NotificationsEnabled ||
            DisplayMode is PreviewOSDisplayMode.NotificationCenter or PreviewOSDisplayMode.LockScreen)
            return false;
        DisplayMode = PreviewOSDisplayMode.NotificationCenter;
        AddEvent("system.notifications.opened", "Notification Center opened", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ShowAppSwitcher()
    {
        if (State != PreviewOSRuntimeState.Running ||
            DisplayMode is PreviewOSDisplayMode.AppSwitcher or PreviewOSDisplayMode.LockScreen)
            return false;
        DisplayMode = PreviewOSDisplayMode.AppSwitcher;
        AddEvent("system.app_switcher.opened", "App Switcher opened", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool LaunchSystemApp(string appName)
    {
        if (State != PreviewOSRuntimeState.Running || string.IsNullOrWhiteSpace(appName))
            return false;
        ActiveSystemAppName = appName.Trim();
        var appId = ActiveSystemAppName.ToLowerInvariant() switch
        {
            "settings" => "settings", "clock" => "clock", "calculator" => "calculator",
            "notes" => "notes", "photos" => "photos", "music" => "music",
            "safari" => "safari", "camera" => "camera", "calendar" => "calendar",
            "files" => "files", _ => string.Empty
        };
        if (string.IsNullOrEmpty(appId)) return false;
        _appLifecycle.Launch(appId);
        DisplayMode = PreviewOSDisplayMode.SystemApp;
        AddEvent("system.app.opened", $"Opened {ActiveSystemAppName}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ReturnHome()
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode == PreviewOSDisplayMode.HomeScreen)
            return false;
        _appLifecycle.ReturnHome();
        DisplayMode = PreviewOSDisplayMode.HomeScreen;
        AddEvent("system.home", "Returned to the PreviewOS home screen", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ShowControlCenter()
    {
        if (State != PreviewOSRuntimeState.Running ||
            DisplayMode is PreviewOSDisplayMode.ControlCenter or PreviewOSDisplayMode.LockScreen)
            return false;
        ControlCenterDetail = null;
        DisplayMode = PreviewOSDisplayMode.ControlCenter;
        AddEvent("system.control_center.opened", "Control Center opened", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool ActivateAppSession(long sessionId)
    {
        if (State != PreviewOSRuntimeState.Running || !_appLifecycle.Activate(sessionId))
            return false;
        var session = _appLifecycle.Foreground!;
        ActiveSystemAppName = session.Definition.DisplayName;
        DisplayMode = session.Definition.Id == "preview-studio"
            ? PreviewOSDisplayMode.App : PreviewOSDisplayMode.SystemApp;
        AddEvent("app.foreground", $"Activated {session.Definition.DisplayName}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool CloseAppSession(long sessionId)
    {
        var keepSwitcherOpen = DisplayMode == PreviewOSDisplayMode.AppSwitcher;
        if (State != PreviewOSRuntimeState.Running || !_appLifecycle.Close(sessionId))
            return false;
        if (_appLifecycle.Foreground is null)
        {
            var recent = _appLifecycle.MostRecentlyActivated();
            if (recent is not null) _appLifecycle.Activate(recent.SessionId);
        }
        var foreground = _appLifecycle.Foreground;
        if (foreground is null)
            DisplayMode = PreviewOSDisplayMode.HomeScreen;
        else
        {
            ActiveSystemAppName = foreground.Definition.DisplayName;
            DisplayMode = foreground.Definition.Id == "preview-studio"
                ? PreviewOSDisplayMode.App : PreviewOSDisplayMode.SystemApp;
        }
        // Closing a card from the App Switcher must leave the switcher visible,
        // just like swiping an app away on the reference iPhone UI.
        if (keepSwitcherOpen) DisplayMode = PreviewOSDisplayMode.AppSwitcher;
        AddEvent("app.closed", $"Closed session {sessionId}", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool DismissSystemOverlay()
    {
        if (State != PreviewOSRuntimeState.Running ||
            DisplayMode is not (PreviewOSDisplayMode.ControlCenter or
                PreviewOSDisplayMode.NotificationCenter or PreviewOSDisplayMode.AppSwitcher))
            return false;
        var foreground = _appLifecycle.Foreground;
        DisplayMode = foreground is null
            ? PreviewOSDisplayMode.HomeScreen
            : foreground.Definition.Id == "preview-studio"
                ? PreviewOSDisplayMode.App : PreviewOSDisplayMode.SystemApp;
        if (foreground is not null) ActiveSystemAppName = foreground.Definition.DisplayName;
        AddEvent("system.overlay.closed", "Returned to the foreground app", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool HandleSystemAppTap(double normalizedX, double normalizedY)
    {
        if (State != PreviewOSRuntimeState.Running || DisplayMode != PreviewOSDisplayMode.SystemApp)
            return false;
        var changed = false;
        switch (ActiveSystemAppName)
        {
            case "Calculator":
            {
                var pixelX = normalizedX * Device.WidthPoints;
                var pixelY = normalizedY * Device.HeightPoints;
                if (pixelY < 270 || pixelY > 650 || pixelX < 18 || pixelX > 386) return false;
                var row = Math.Clamp((int)((pixelY - 270) / 78), 0, 4);
                var column = Math.Clamp((int)((pixelX - 18) / 94), 0, 3);
                if (row == 4)
                    column = pixelX < 112 ? 0 : pixelX < 206 ? 1 : pixelX < 300 ? 2 : 3;
                var key = new[,] {
                    { "AC", "+/-", "%", "÷" },
                    { "7", "8", "9", "×" },
                    { "4", "5", "6", "−" },
                    { "1", "2", "3", "+" },
                    { "0", ".", "=", "=" }
                }[row, column];
                changed = _systemApps.PressCalculator(key);
                break;
            }
            case "Clock":
                if (normalizedY is >= 0.35 and <= 0.49) { _systemApps.ToggleStopwatch(); changed = true; }
                else if (normalizedY is >= 0.50 and <= 0.62) { _systemApps.ResetStopwatch(); changed = true; }
                break;
            case "Notes":
                if (normalizedY is >= 0.14 and <= 0.24) { _systemApps.AddNote(); changed = true; }
                break;
            case "Music":
                if (normalizedY is >= 0.34 and <= 0.55) { _systemApps.ToggleMusic(); changed = true; }
                break;
            case "Photos":
                if (normalizedY is >= 0.24 and <= 0.76)
                {
                    var col = Math.Clamp((int)(normalizedX * 3), 0, 2);
                    var row = Math.Clamp((int)((normalizedY - 0.24) / 0.18), 0, 2);
                    _systemApps.SelectPhoto(row * 3 + col);
                    changed = true;
                }
                break;
            case "Calendar":
                if (normalizedY is >= 0.19 and <= 0.29)
                {
                    _systemApps.ChangeCalendarMonth(normalizedX < 0.5 ? -1 : 1);
                    changed = true;
                }
                else if (normalizedY is >= 0.34 and <= 0.68)
                {
                    var day = Math.Clamp((int)((normalizedY - 0.34) / 0.34 * 31) + 1, 1, 31);
                    _systemApps.SelectCalendarDay(day);
                    changed = true;
                }
                break;
            case "Files":
                if (normalizedY is >= 0.23 and <= 0.62)
                {
                    var row = Math.Clamp((int)((normalizedY - 0.23) / 0.13), 0, 3);
                    _systemApps.OpenFilesFolder(new[] { "iCloud Drive", "ダウンロード", "書類", "最近削除した項目" }[row]);
                    changed = true;
                }
                else if (normalizedY is >= 0.65 and <= 0.75)
                {
                    _systemApps.NavigateFilesBack();
                    changed = true;
                }
                break;
            case "Safari":
                if (normalizedY is >= 0.17 and <= 0.27)
                {
                    _systemApps.SetSafariAddress("previewos.local");
                    changed = true;
                }
                else if (normalizedY is >= 0.70 and <= 0.82)
                {
                    if (normalizedX >= 0.72) _systemApps.AddSafariTab();
                    else if (normalizedX <= 0.28) _systemApps.CloseSafariTab();
                    else _systemApps.SetSafariAddress("previewos.local");
                    changed = true;
                }
                break;
            case "Camera":
                if (normalizedY is >= 0.68 and <= 0.83)
                {
                    if (normalizedX >= 0.72) _systemApps.ToggleCameraGrid();
                    else _systemApps.CapturePhoto();
                    changed = true;
                }
                break;
        }
        if (changed)
        {
            Revision++;
            AddEvent("system.app.interaction", $"Interacted with {ActiveSystemAppName}", Revision);
            SceneInvalidated?.Invoke();
        }
        return changed;
    }

    public bool AppendNoteText(string text)
    {
        if (DisplayMode != PreviewOSDisplayMode.SystemApp || ActiveSystemAppName != "Notes" ||
            string.IsNullOrEmpty(text)) return false;
        _systemApps.UpdateSelectedNote(_systemApps.SelectedNoteTitle, _systemApps.SelectedNoteBody + text);
        Revision++;
        AddEvent("notes.edited", "Note text entered", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    public bool HandleNoteKey(string key)
    {
        if (DisplayMode != PreviewOSDisplayMode.SystemApp || ActiveSystemAppName != "Notes") return false;
        var body = _systemApps.SelectedNoteBody;
        if (key == "Back" && body.Length > 0) body = body[..^1];
        else if (key == "Enter") body += Environment.NewLine;
        else return false;
        _systemApps.UpdateSelectedNote(_systemApps.SelectedNoteTitle, body);
        Revision++;
        AddEvent("notes.edited", "Note text edited", Revision);
        SceneInvalidated?.Invoke();
        return true;
    }

    // These normalized bounds match the rendered vertical tracks in the iPhone 17 Pro Control Center.
    private static bool IsControlCenterSlider(double x, double y)
        => y is >= 0.50 and <= 0.90 &&
           (x is >= 0.20 and <= 0.34 || x is >= 0.61 and <= 0.75);

    private void UpdateControlCenterSlider(double x, double y)
    {
        const double trackTop = 443d / 874d;
        const double trackBottom = 773d / 874d;
        var value = Math.Clamp((trackBottom - y) / (trackBottom - trackTop), 0, 1);
        if (x is >= 0.20 and <= 0.34 && y is >= 0.50 and <= 0.90)
            Brightness = Math.Clamp(value, 0.05, 1);
        else if (x is >= 0.61 and <= 0.75 && y is >= 0.50 and <= 0.90)
            Volume = value;
        else
            return;

        Revision++;
        SaveSystemSettings();
        AddEvent("system.media.changed", "Brightness or volume changed", Revision);
        SceneInvalidated?.Invoke();
    }

    private void ToggleControlCenterSetting(double x, double y)
    {
        if (PreviewOSSystemCompositor.TryHitControlCenterToggle(x, y, out var control))
        {
            ToggleControlCenterSetting(control);
            return;
        }

        if (IsControlCenterSlider(x, y))
            UpdateControlCenterSlider(x, y);
    }

    private void ToggleControlCenterSetting(string control)
    {
        switch (control)
        {
            case "wifi":
                WifiEnabled = !WifiEnabled;
                if (WifiEnabled) AirplaneModeEnabled = false;
                break;
            case "bluetooth":
                BluetoothEnabled = !BluetoothEnabled;
                break;
            case "airplane":
                AirplaneModeEnabled = !AirplaneModeEnabled;
                if (AirplaneModeEnabled) WifiEnabled = false;
                break;
            case "focus":
                FocusEnabled = !FocusEnabled;
                break;
            case "flashlight":
                FlashlightEnabled = !FlashlightEnabled;
                break;
            case "notifications":
                NotificationsEnabled = !NotificationsEnabled;
                break;
            default:
                return;
        }
        Revision++;
        SaveSystemSettings();
        AddEvent("system.setting.changed", $"Control Center: {control}", Revision);
        AddEvent("settings.synced", $"System setting synchronized: {control}", Revision);
        SceneInvalidated?.Invoke();
    }

    private void HandleControlCenterDetailTap(double x, double y)
    {
        if (y is >= 0.04 and <= 0.09)
        {
            ControlCenterDetail = null;
            AddEvent("system.control_center.detail.closed", "Closed connectivity details", Revision);
            SceneInvalidated?.Invoke();
            return;
        }

        if (y is >= 0.36 and <= 0.54 && (ControlCenterDetail is "wifi" or "bluetooth"))
        {
            ToggleControlCenterSetting(ControlCenterDetail);
            return;
        }
    }

    private void HandleSettingsDetailTap(double x, double y)
    {
        if (y is >= 0.14 and <= 0.24)
        {
            ActiveSystemAppName = "Settings";
            Revision++;
            AddEvent("settings.navigation", "Returned to Settings", Revision);
            SceneInvalidated?.Invoke();
            return;
        }
        if (ActiveSystemAppName == "Display & Brightness" && y is >= 0.32 and <= 0.46)
        {
            Brightness = Math.Clamp((x - 0.18) / 0.64, 0.05, 1);
            Revision++;
            SaveSystemSettings();
            AddEvent("settings.changed", "Brightness changed from Settings", Revision);
            AddEvent("system.setting.changed", "Brightness synchronized with Control Center", Revision);
            SceneInvalidated?.Invoke();
        }
        else if (ActiveSystemAppName == "Display & Brightness" && y is >= 0.48 and <= 0.58)
        {
            FocusEnabled = !FocusEnabled;
            Revision++;
            SaveSystemSettings();
            AddEvent("settings.changed", "Display preview option toggled", Revision);
            SceneInvalidated?.Invoke();
        }
        else if (ActiveSystemAppName == "General" && y is >= 0.28 and <= 0.42)
        {
            Revision++;
            AddEvent("settings.info", "PreviewOS is up to date (simulated)", Revision);
            SceneInvalidated?.Invoke();
        }
    }
    private void HandleSettingsRow(string setting)
    {
        switch (setting)
        {
            case "wifi":
                WifiEnabled = !WifiEnabled;
                if (WifiEnabled) AirplaneModeEnabled = false;
                break;
            case "bluetooth":
                BluetoothEnabled = !BluetoothEnabled;
                break;
            case "airplane":
                AirplaneModeEnabled = !AirplaneModeEnabled;
                if (AirplaneModeEnabled) WifiEnabled = false;
                break;
            case "focus":
                FocusEnabled = !FocusEnabled;
                break;
            case "notifications":
                NotificationsEnabled = !NotificationsEnabled;
                break;
            case "display":
                ActiveSystemAppName = "Display & Brightness";
                AddEvent("settings.navigation", "Opened Display & Brightness", Revision);
                SceneInvalidated?.Invoke();
                return;
            case "general":
                ActiveSystemAppName = "General";
                AddEvent("settings.navigation", "Opened General", Revision);
                SceneInvalidated?.Invoke();
                return;
            case "cellular":
                AddEvent("settings.info", "Cellular settings are not connected to a carrier", Revision);
                break;
            case "battery":
                AddEvent("settings.info", $"Battery level: {BatteryPercent}%", Revision);
                break;
            default:
                return;
        }

        Revision++;
        SaveSystemSettings();
        AddEvent("settings.changed", $"Settings row changed: {setting}", Revision);
        SceneInvalidated?.Invoke();
    }

    private void OnInputRouted(PreviewOSInputEvent input)
    {
        if (State != PreviewOSRuntimeState.Running) return;
        var point = string.Create(CultureInfo.InvariantCulture,
            $"({input.NormalizedX:P0}, {input.NormalizedY:P0})");
        var message = input.Gesture == PreviewOSGesture.None
            ? $"{input.Phase}: {point}"
            : $"{input.Gesture}: {point}";
        AddEvent("input." + input.Phase.ToString().ToLowerInvariant(), message, Revision);

        if (DisplayMode == PreviewOSDisplayMode.ControlCenter)
        {
            if (input.Phase == PreviewOSPointerPhase.Began &&
                IsControlCenterSlider(input.NormalizedX, input.NormalizedY))
            {
                ControlCenterSliderActive = true;
                UpdateControlCenterSlider(input.NormalizedX, input.NormalizedY);
            }
            else if (input.Phase == PreviewOSPointerPhase.Moved && ControlCenterSliderActive)
            {
                UpdateControlCenterSlider(input.NormalizedX, input.NormalizedY);
            }
            else if (input.Phase == PreviewOSPointerPhase.Ended && ControlCenterSliderActive)
            {
                UpdateControlCenterSlider(input.NormalizedX, input.NormalizedY);
                ControlCenterSliderActive = false;
                return;
            }
            else if (input.Phase == PreviewOSPointerPhase.Cancelled)
            {
                ControlCenterSliderActive = false;
            }
        }

        var tabBarTopForPointer = (Device.HeightPoints - Device.SafeArea.Bottom -
            PreviewOSSystemCompositor.TabBarHeight) / Device.HeightPoints;
        if (DisplayMode == PreviewOSDisplayMode.App && Root?.Type == "TabView")
        {
            if (input.Phase == PreviewOSPointerPhase.Began &&
                input.NormalizedY >= tabBarTopForPointer)
            {
                TabBarLensActive = true;
                TabBarLensX = input.NormalizedX;
                SceneInvalidated?.Invoke();
            }
            else if (input.Phase == PreviewOSPointerPhase.Moved && TabBarLensActive)
            {
                TabBarLensX = input.NormalizedX;
                var liveTab = Math.Clamp((int)(input.NormalizedX * Root.Children.Count), 0,
                    Root.Children.Count - 1);
                SelectTab(liveTab);
                SceneInvalidated?.Invoke();
            }
            else if (input.Phase is PreviewOSPointerPhase.Ended or PreviewOSPointerPhase.Cancelled &&
                     TabBarLensActive)
            {
                if (input.Phase == PreviewOSPointerPhase.Ended)
                {
                    TabBarLensX = input.NormalizedX;
                    var finalTab = Math.Clamp((int)(input.NormalizedX * Root.Children.Count), 0,
                        Root.Children.Count - 1);
                    SelectTab(finalTab);
                }
                TabBarLensActive = false;
                SceneInvalidated?.Invoke();
            }
        }

        if (input.Phase != PreviewOSPointerPhase.Ended || input.Gesture == PreviewOSGesture.None)
            return;

        var startX = input.NormalizedX - input.DeltaX;
        var startY = input.NormalizedY - input.DeltaY;
        var isSwipe = input.Gesture == PreviewOSGesture.Swipe;
        var isTap = input.Gesture == PreviewOSGesture.Tap;

        if (DisplayMode == PreviewOSDisplayMode.App)
        {
            if (isTap && input.NormalizedY <= (DynamicIslandExpanded ? 0.19 : 0.06) &&
                input.NormalizedX is >= 0.05 and <= 0.95)
                HandleDynamicIslandTap(input.NormalizedX, input.NormalizedY);
            else if (isSwipe && startY >= 0.88 && input.DeltaY <= -0.10)
            {
                if (input.Duration >= TimeSpan.FromMilliseconds(500))
                    ShowAppSwitcher();
                else
                    ShowHomeScreen();
            }
            else if (isSwipe && startY <= 0.10 && input.DeltaY >= 0.10)
            {
                if (startX >= 0.72) ShowControlCenter();
                else ShowNotificationCenter();
            }
            else if (isTap && Root?.Type == "TabView")
            {
                var tabBarTop = (Device.HeightPoints - Device.SafeArea.Bottom -
                    PreviewOSSystemCompositor.TabBarHeight) / Device.HeightPoints;
                if (input.NormalizedY >= tabBarTop && Root.Children.Count > 0)
                {
                    var tab = Math.Clamp((int)(input.NormalizedX * Root.Children.Count), 0,
                        Root.Children.Count - 1);
                    SelectTab(tab);
                }
            }
        }
        else if (DisplayMode == PreviewOSDisplayMode.HomeScreen)
        {
            if (isTap && input.NormalizedY <= (DynamicIslandExpanded ? 0.19 : 0.06) &&
                input.NormalizedX is >= 0.05 and <= 0.95)
                HandleDynamicIslandTap(input.NormalizedX, input.NormalizedY);
            else if (HomeScreenEditing && isSwipe && input.NormalizedY is >= 0.30 and <= 0.57)
            {
                var from = HomeScreenSelectedSlot;
                var column = Math.Clamp((int)(input.NormalizedX * 4), 0, 3);
                var row = input.NormalizedY < 0.445 ? 0 : 1;
                MoveHomeScreenApp(from, row * 4 + column);
            }
            else if (isSwipe && Math.Abs(input.DeltaX) >= 0.12)
                ChangeHomeScreenPage(input.DeltaX < 0 ? 1 : -1);
            else if (isSwipe && startY <= 0.10 && input.DeltaY >= 0.10)
            {
                if (startX >= 0.72) ShowControlCenter();
                else ShowNotificationCenter();
            }
            else if (input.Gesture == PreviewOSGesture.LongPress &&
                     PreviewOSSystemCompositor.TryHitHomeScreenSlot(input.NormalizedX, input.NormalizedY, out var editSlot))
                BeginHomeScreenEditing(editSlot);
            else if (isTap && HomeScreenEditing)
                EndHomeScreenEditing();
            else if (isTap && PreviewOSSystemCompositor.TryHitHomeScreenSlot(
                         input.NormalizedX, input.NormalizedY, out var appSlot))
            {
                var appName = CurrentHomeScreenApps[appSlot];
                if (appName == "Preview") LaunchPreview();
                else LaunchSystemApp(appName);
            }
            else if (isTap && PreviewOSSystemCompositor.IsPreviewLaunchTarget(
                         input.NormalizedX, input.NormalizedY))
                LaunchPreview();
        }
        else if (DisplayMode == PreviewOSDisplayMode.ControlCenter)
        {
            if (ControlCenterDetail is not null)
            {
                if (isSwipe && input.DeltaY <= -0.08 && startY >= 0.72)
                    ControlCenterDetail = null;
                else if (isTap)
                    HandleControlCenterDetailTap(input.NormalizedX, input.NormalizedY);
                if (input.Gesture == PreviewOSGesture.Swipe || isTap)
                    SceneInvalidated?.Invoke();
            }
            else if (isSwipe && startY >= 0.78 && input.DeltaY <= -0.08)
                DismissSystemOverlay();
            else if (input.Gesture == PreviewOSGesture.LongPress &&
                     PreviewOSSystemCompositor.TryHitControlCenterToggle(
                         input.NormalizedX, input.NormalizedY, out var detailControl) &&
                     detailControl is "wifi" or "bluetooth")
            {
                ControlCenterDetail = detailControl;
                AddEvent("system.control_center.detail.opened", $"Opened {detailControl} details", Revision);
                SceneInvalidated?.Invoke();
            }
            else if (isTap)
                ToggleControlCenterSetting(input.NormalizedX, input.NormalizedY);
        }
        else if (DisplayMode == PreviewOSDisplayMode.NotificationCenter)
        {
            if (isSwipe && input.DeltaY <= -0.08)
                DismissSystemOverlay();
            else if (isTap)
                LaunchPreview();
        }
        else if (DisplayMode == PreviewOSDisplayMode.LockScreen)
        {
            if (isSwipe && input.DeltaY <= -0.08 || isTap)
                Unlock();
        }
        else if (DisplayMode == PreviewOSDisplayMode.AppSwitcher)
        {
            if (isSwipe && input.DeltaY <= -0.08 &&
                PreviewOSSystemCompositor.TryHitAppSwitcherTarget(
                    startX, startY, AppSessions, out var swipedSessionId, out _))
            {
                CloseAppSession(swipedSessionId);
            }
            else if (isTap && PreviewOSSystemCompositor.TryHitAppSwitcherTarget(
                    input.NormalizedX, input.NormalizedY, AppSessions,
                    out var sessionId, out var closeSession))
            {
                if (closeSession) CloseAppSession(sessionId);
                else ActivateAppSession(sessionId);
            }
            else if (isSwipe && input.DeltaY >= 0.08)
                ReturnHome();
        }
        else if (DisplayMode == PreviewOSDisplayMode.SystemApp)
        {
            if (isTap && input.NormalizedY <= 0.06 &&
                input.NormalizedX is >= 0.34 and <= 0.66)
                ToggleDynamicIsland();
            else if (isSwipe && startY >= 0.88 && input.DeltaY <= -0.10)
                ReturnHome();
            else if (isTap && (ActiveSystemAppName == "Display & Brightness" || ActiveSystemAppName == "General"))
                HandleSettingsDetailTap(input.NormalizedX, input.NormalizedY);
            else if (isTap && ActiveSystemAppName != "Settings")
                HandleSystemAppTap(input.NormalizedX, input.NormalizedY);
            else if (isTap && ActiveSystemAppName == "Settings" &&
                     PreviewOSSystemCompositor.TryHitSettingsRow(input.NormalizedY, out var setting))
            {
                HandleSettingsRow(setting);
            }
            else if (isTap && PreviewOSSystemCompositor.TryHitSystemAppAction(
                         input.NormalizedY, out var action))
            {
                switch (action)
                {
                    case "lock": ShowLockScreen(); break;
                    case "home": ReturnHome(); break;
                    case "preview": LaunchPreview(); break;
                }
            }
        }
    }

    private void TransitionTo(PreviewOSRuntimeState next, string message)
    {
        State = next;
        StatusChanged?.Invoke(new PreviewOSRuntimeStatus(State, Revision, message, DateTimeOffset.Now));
    }

    private void AddEvent(string kind, string message, long revision)
    {
        _events.Add(new PreviewOSRuntimeEvent(kind, message, DateTimeOffset.Now, revision));
        if (_events.Count > MaximumEventHistory)
            _events.RemoveRange(0, _events.Count - MaximumEventHistory);
    }
}
