using System.Globalization;

namespace SwiftUIPreviewStudio;

internal enum PreviewOSRuntimeState
{
    Stopped,
    Booting,
    Running,
    Paused,
    Faulted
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

    public PreviewOSRuntime(PreviewOSDeviceProfile device)
    {
        Device = device ?? throw new ArgumentNullException(nameof(device));
        Input = new PreviewOSInputRouter();
        System = new PreviewOSSystemCompositor(device);
        System.StateChanged += _ => SceneInvalidated?.Invoke();
        Input.Routed += OnInputRouted;
    }

    public PreviewOSDeviceProfile Device { get; }
    public PreviewOSRuntimeState State { get; private set; } = PreviewOSRuntimeState.Stopped;
    public UiNode? Root { get; private set; }
    public long Revision { get; private set; }
    public int SelectedTabIndex { get; private set; }
    public PreviewOSLayoutSnapshot? LastLayout { get; private set; }
    public PreviewOSInputRouter Input { get; }
    public PreviewOSSystemCompositor System { get; }
    public IReadOnlyList<PreviewOSRuntimeEvent> Events => _events;

    public event Action<PreviewOSRuntimeStatus>? StatusChanged;
    public event Action? SceneInvalidated;

    public void LoadScene(UiNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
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

    private void OnInputRouted(PreviewOSInputEvent input)
    {
        if (State != PreviewOSRuntimeState.Running) return;

        if (System.HandleGesture(input))
        {
            AddEvent("system.gesture", $"System surface changed to {System.Surface}", Revision);
            return;
        }

        var point = string.Create(CultureInfo.InvariantCulture,
            $"({input.NormalizedX:P0}, {input.NormalizedY:P0})");
        var message = input.Gesture == PreviewOSGesture.None
            ? $"{input.Phase}: {point}"
            : $"{input.Gesture}: {point}";
        AddEvent("input." + input.Phase.ToString().ToLowerInvariant(), message, Revision);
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
