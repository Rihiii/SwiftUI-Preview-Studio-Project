namespace SwiftUIPreviewStudio;

/// <summary>
/// PreviewOS-owned application catalogue and foreground/background lifecycle.
/// This is intentionally a preview runtime model; it does not launch native iOS apps.
/// </summary>
internal sealed class PreviewOSAppLifecycle
{
    private readonly List<PreviewOSAppSession> _sessions = new();
    private long _nextSessionId;

    public IReadOnlyList<PreviewOSAppSession> Sessions => _sessions;
    public PreviewOSAppSession? Foreground { get; private set; }

    public static IReadOnlyList<PreviewOSAppDefinition> SystemApps { get; } =
    [
        new("preview-studio", "Preview Studio", "P", "#087AFF", true),
        new("settings", "Settings", "⚙", "#858B98", true),
        new("clock", "Clock", "◷", "#242832", true),
        new("calculator", "Calculator", "＋", "#F39A32", true),
        new("notes", "Notes", "▤", "#F5D64E", true),
        new("photos", "Photos", "✿", "#E8EAF0", true),
        new("music", "Music", "♫", "#E84B72", true),
        new("safari", "Safari", "◉", "#258DE8", true),
        new("camera", "Camera", "◉", "#30343B", true),
        new("calendar", "Calendar", "28", "#FFFFFF", true),
        new("files", "Files", "▤", "#4AA5F5", true)
    ];

    public PreviewOSAppSession Launch(string appId)
    {
        var definition = SystemApps.FirstOrDefault(x =>
            string.Equals(x.Id, appId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown PreviewOS app: {appId}", nameof(appId));

        if (Foreground is not null)
        {
            var foregroundIndex = _sessions.FindIndex(x => x.SessionId == Foreground.SessionId);
            if (foregroundIndex >= 0)
            {
                var suspended = _sessions[foregroundIndex] with
                {
                    State = PreviewOSAppSessionState.Suspended
                };
                _sessions[foregroundIndex] = suspended;
                Foreground = suspended;
            }
        }

        var existing = _sessions.FirstOrDefault(x => x.Definition.Id == definition.Id);
        var session = existing is null
            ? new PreviewOSAppSession(++_nextSessionId, definition, PreviewOSAppSessionState.Active,
                DateTimeOffset.UtcNow)
            : existing with { State = PreviewOSAppSessionState.Active, LastActivatedAt = DateTimeOffset.UtcNow };

        if (existing is null) _sessions.Add(session);
        else _sessions[_sessions.IndexOf(existing)] = session;

        Foreground = session;
        return session;
    }

    public bool ReturnHome()
    {
        if (Foreground is null) return false;
        var index = _sessions.FindIndex(x => x.SessionId == Foreground.SessionId);
        if (index >= 0) _sessions[index] = _sessions[index] with { State = PreviewOSAppSessionState.Suspended };
        Foreground = null;
        return true;
    }

    public bool Close(long sessionId)
    {
        var index = _sessions.FindIndex(x => x.SessionId == sessionId);
        if (index < 0) return false;
        var wasForeground = Foreground?.SessionId == sessionId;
        _sessions.RemoveAt(index);
        if (wasForeground) Foreground = null;
        return true;
    }

    public PreviewOSAppSession? Find(long sessionId) =>
        _sessions.FirstOrDefault(x => x.SessionId == sessionId);

    public PreviewOSAppSession? MostRecentlyActivated() =>
        _sessions.OrderByDescending(x => x.LastActivatedAt).FirstOrDefault();

    public bool Activate(long sessionId)
    {
        var target = _sessions.FirstOrDefault(x => x.SessionId == sessionId);
        if (target is null) return false;
        if (Foreground is not null)
        {
            var oldIndex = _sessions.FindIndex(x => x.SessionId == Foreground.SessionId);
            if (oldIndex >= 0)
                _sessions[oldIndex] = _sessions[oldIndex] with { State = PreviewOSAppSessionState.Suspended };
        }
        var active = target with { State = PreviewOSAppSessionState.Active, LastActivatedAt = DateTimeOffset.UtcNow };
        _sessions[_sessions.FindIndex(x => x.SessionId == sessionId)] = active;
        Foreground = active;
        return true;
    }
}

internal sealed record PreviewOSAppDefinition(
    string Id, string DisplayName, string Glyph, string AccentColor, bool IsSystemApp);

internal enum PreviewOSAppSessionState { Active, Suspended }

internal sealed record PreviewOSAppSession(
    long SessionId,
    PreviewOSAppDefinition Definition,
    PreviewOSAppSessionState State,
    DateTimeOffset LastActivatedAt);
