using System.Diagnostics;
using System.Globalization;

namespace SwiftUIPreviewStudio;

/// <summary>State owned by the PreviewOS versions of built-in system apps.</summary>
internal sealed class PreviewOSSystemAppState
{
    private readonly Stopwatch _stopwatch = new();
    private readonly List<PreviewOSNote> _notes =
    [
        new(1, "PreviewOSへようこそ", "ここにメモを作成できます。")
    ];
    private long _nextNoteId = 1;
    private decimal? _calculatorAccumulator;
    private string? _calculatorPendingOperator;
    private bool _calculatorStartsNewEntry;

    public string CalculatorDisplay { get; private set; } = "0";
    public string CalculatorExpression { get; private set; } = "";
    public bool StopwatchRunning => _stopwatch.IsRunning;
    public TimeSpan StopwatchElapsed => _stopwatch.Elapsed;
    public bool MusicPlaying { get; private set; }
    public string MusicTrack { get; private set; } = "PreviewOS Session";
    public IReadOnlyList<PreviewOSNote> Notes => _notes;
    public long SelectedNoteId { get; private set; } = 1;
    public string SelectedNoteTitle => _notes.First(x => x.Id == SelectedNoteId).Title;
    public string SelectedNoteBody => _notes.First(x => x.Id == SelectedNoteId).Body;

    public bool PressCalculator(string key)
    {
        if (key == "AC")
        {
            CalculatorDisplay = "0";
            CalculatorExpression = "";
            _calculatorAccumulator = null;
            _calculatorPendingOperator = null;
            _calculatorStartsNewEntry = false;
            return true;
        }
        if (key == "+/-")
        {
            if (decimal.TryParse(CalculatorDisplay, NumberStyles.Number, CultureInfo.InvariantCulture, out var signed))
                CalculatorDisplay = Format(-signed);
            return true;
        }
        if (key == "%")
        {
            if (decimal.TryParse(CalculatorDisplay, NumberStyles.Number, CultureInfo.InvariantCulture, out var percent))
                CalculatorDisplay = Format(percent / 100m);
            return true;
        }
        if (key == ".")
        {
            if (_calculatorStartsNewEntry) { CalculatorDisplay = "0"; _calculatorStartsNewEntry = false; }
            if (!CalculatorDisplay.Contains('.')) CalculatorDisplay += ".";
            return true;
        }
        if (key.Length == 1 && char.IsDigit(key[0]))
        {
            if (_calculatorStartsNewEntry || CalculatorDisplay == "0") CalculatorDisplay = key;
            else if (CalculatorDisplay.Length < 14) CalculatorDisplay += key;
            _calculatorStartsNewEntry = false;
            return true;
        }
        if (key is "+" or "−" or "×" or "÷")
        {
            if (decimal.TryParse(CalculatorDisplay, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                if (_calculatorAccumulator.HasValue && _calculatorPendingOperator is not null)
                    value = Calculate(_calculatorAccumulator.Value, value, _calculatorPendingOperator);
                _calculatorAccumulator = value;
                _calculatorPendingOperator = key;
                CalculatorDisplay = Format(value);
                CalculatorExpression = Format(value) + " " + key;
                _calculatorStartsNewEntry = true;
            }
            return true;
        }
        if (key == "=" && _calculatorAccumulator.HasValue && _calculatorPendingOperator is not null &&
            decimal.TryParse(CalculatorDisplay, NumberStyles.Number, CultureInfo.InvariantCulture, out var right))
        {
            var left = _calculatorAccumulator.Value;
            var result = Calculate(left, right, _calculatorPendingOperator);
            CalculatorExpression = Format(left) + " " + _calculatorPendingOperator + " " + Format(right) + " =";
            CalculatorDisplay = Format(result);
            _calculatorAccumulator = null;
            _calculatorPendingOperator = null;
            _calculatorStartsNewEntry = true;
            return true;
        }
        return false;
    }

    public void ToggleStopwatch()
    {
        if (_stopwatch.IsRunning) _stopwatch.Stop();
        else _stopwatch.Start();
    }

    public void ResetStopwatch() => _stopwatch.Reset();
    public void ToggleMusic() => MusicPlaying = !MusicPlaying;

    public long AddNote()
    {
        var id = ++_nextNoteId;
        _notes.Insert(0, new PreviewOSNote(id, "新規メモ", ""));
        SelectedNoteId = id;
        return id;
    }

    public bool SelectNote(long id)
    {
        if (_notes.All(x => x.Id != id)) return false;
        SelectedNoteId = id;
        return true;
    }

    public bool UpdateSelectedNote(string title, string body)
    {
        var index = _notes.FindIndex(x => x.Id == SelectedNoteId);
        if (index < 0) return false;
        _notes[index] = _notes[index] with
        {
            Title = string.IsNullOrWhiteSpace(title) ? "新規メモ" : title.Trim(),
            Body = body
        };
        return true;
    }

    public int PhotoSelectedIndex { get; private set; }
    public int PhotoCount { get; } = 12;
    public DateTime CalendarMonth { get; private set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public int CalendarSelectedDay { get; private set; } = DateTime.Today.Day;
    public string FilesCurrentFolder { get; private set; } = "最近使った項目";
    public int FilesNavigationDepth { get; private set; }
    public string SafariAddress { get; private set; } = "previewos.local";
    public int SafariTabCount { get; private set; } = 1;
    public int SafariHistoryIndex { get; private set; }
    public int CameraCaptureCount { get; private set; }
    public bool CameraGridEnabled { get; private set; }

    public void SelectPhoto(int index) => PhotoSelectedIndex = Math.Clamp(index, 0, PhotoCount - 1);
    public void ChangeCalendarMonth(int delta)
    {
        CalendarMonth = CalendarMonth.AddMonths(delta);
        CalendarSelectedDay = Math.Min(CalendarSelectedDay, DateTime.DaysInMonth(CalendarMonth.Year, CalendarMonth.Month));
    }
    public void SelectCalendarDay(int day)
    {
        if (day >= 1 && day <= DateTime.DaysInMonth(CalendarMonth.Year, CalendarMonth.Month)) CalendarSelectedDay = day;
    }
    public void OpenFilesFolder(string folder)
    {
        FilesCurrentFolder = folder;
        FilesNavigationDepth = Math.Min(FilesNavigationDepth + 1, 12);
    }
    public void NavigateFilesBack()
    {
        if (FilesNavigationDepth > 0) FilesNavigationDepth--;
        FilesCurrentFolder = FilesNavigationDepth == 0 ? "最近使った項目" : "iCloud Drive";
    }
    public void SetSafariAddress(string address)
    {
        if (!string.IsNullOrWhiteSpace(address)) SafariAddress = address.Trim();
        SafariHistoryIndex++;
    }
    public void AddSafariTab() => SafariTabCount = Math.Min(SafariTabCount + 1, 99);
    public void CloseSafariTab() => SafariTabCount = Math.Max(1, SafariTabCount - 1);
    public void CapturePhoto() => CameraCaptureCount++;
    public void ToggleCameraGrid() => CameraGridEnabled = !CameraGridEnabled;

    private static decimal Calculate(decimal left, decimal right, string op) => op switch
    private static decimal Calculate(decimal left, decimal right, string op) => op switch
    {
        "+" => left + right,
        "−" => left - right,
        "×" => left * right,
        "÷" when right != 0 => left / right,
        "÷" => 0,
        _ => right
    };

    private static string Format(decimal value) =>
        value.ToString("0.################", CultureInfo.InvariantCulture);
}

internal sealed record PreviewOSNote(long Id, string Title, string Body);
