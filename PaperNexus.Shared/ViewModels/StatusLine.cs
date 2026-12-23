using CommunityToolkit.Mvvm.ComponentModel;

namespace PaperNexus.ViewModels;

// What a status line looks like: white while something runs, green when an action worked, red
// when it failed.
public enum StatusTone
{
    Neutral,
    Success,
    Error,
}

// When an action started, for StatusLine to tell a result of something the person did after a
// failure was shown from the late result of something already under way. An action takes one
// (Now) before it does anything and hands it over with its result. The order is counted, not
// timed, so two in the same instant still have one.
public readonly record struct ActionStart
{
    private static long _last;

    private readonly long _order;

    private ActionStart(long order) => _order = order;

    // For a result nobody asked for (the gallery listed because its tab was opened): it counts as
    // started before everything, so it never takes a failure away.
    public static ActionStart ByItself => default;

    public static ActionStart Now() => new(Interlocked.Increment(ref _last));

    public bool IsAfter(ActionStart other) => _order > other._order;
}

// The line that says what an action came to: the desktop's status bar, and the strip on each phone
// tab. Every screen that confirms its actions owns one, so what stays and what goes is decided
// once, here (issue #278):
//
// - What worked shows for three seconds. A "working" sentence holds until the next line.
// - A failure stays until the person closes it (the view's cross calls Clear) or something they
//   do afterwards works. The newest failure replaces the one before.
// - The result of an action that started before the failure was shown is not that: a download
//   finishing, or the save of the very change that failed, leaves the failure in place.
public sealed partial class StatusLine : ObservableObject, IDisposable
{
    // How long a confirmation stays.
    internal const int DurationMs = 3000;

    private readonly bool _failuresStay;
    private readonly object _lock = new();
    private CancellationTokenSource _clearCts = new();

    // When the failure now showing was shown.
    private ActionStart _failureShown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    [NotifyPropertyChangedFor(nameof(CanClose))]
    [NotifyPropertyChangedFor(nameof(MarkedMessage))]
    private string? _message;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSuccess))]
    [NotifyPropertyChangedFor(nameof(IsError))]
    [NotifyPropertyChangedFor(nameof(CanClose))]
    [NotifyPropertyChangedFor(nameof(MarkedMessage))]
    private StatusTone _tone;

    // failuresStay is false only for the phone's Current tab, whose lines issue #278 left as they
    // were: its failures go after three seconds like the rest.
    public StatusLine(bool failuresStay = true) => _failuresStay = failuresStay;

    // A failure was shown again in the same words (a second try that failed too). Nothing on the
    // line changes then, so the view makes it visibly appear again.
    public event Action? ShownAgain;

    public bool IsShown => Message is not null;

    // The line as the desktop shows it: a tick before what worked, a cross before a failure,
    // nothing before a neutral line. Empty when there is no line.
    public string MarkedMessage
    {
        get
        {
            if (Message is null)
                return string.Empty;
            var mark = Tone switch
            {
                StatusTone.Success => "\u2713 ",
                StatusTone.Error => "\u2717 ",
                _ => string.Empty,
            };
            return mark + Message;
        }
    }

    public bool IsSuccess => Tone == StatusTone.Success;

    public bool IsError => Tone == StatusTone.Error;

    // A failure that stays is closed by the person; nothing else needs closing.
    public bool CanClose => IsShown && IsError && _failuresStay;

    // Shows a line, replacing any earlier one, unless a failure is showing that started's action
    // did not come after. hold keeps a "working" line until the next one; other lines go after
    // durationMs, and failures stay.
    public void Show(string message, StatusTone tone, ActionStart started, bool hold = false, int durationMs = DurationMs)
    {
        CancellationTokenSource cts;
        lock (_lock)
        {
            if (tone != StatusTone.Error && CanClose && !started.IsAfter(_failureShown))
                return;
            cts = RestartClock();
            if (tone == StatusTone.Error)
                _failureShown = ActionStart.Now();
        }

        var again = tone == StatusTone.Error && IsError && Message == message;
        Tone = tone;
        Message = message;
        if (again)
            ShownAgain?.Invoke();
        var stays = hold || (tone == StatusTone.Error && _failuresStay);
        if (!stays)
            _ = ClearAfterAsync(durationMs, cts);
    }

    // Shows what did not work. It stays, whenever its action started.
    public void ShowFailure(string message) => Show(message, StatusTone.Error, ActionStart.Now());

    // Shows a line a settings group reported.
    public void Show(SettingsStatus status)
    {
        status.ThrowIfNull();
        if (status.Text is null)
            ActionWorked(status.Started);
        else
            Show(status.Text, status.Tone, status.Started, durationMs: status.DurationMs);
    }

    // An action worked that shows its result elsewhere (a card's heart, a page in the browser)
    // and has no line: it takes away a failure shown before it started, as a line would.
    public void ActionWorked(ActionStart started)
    {
        lock (_lock)
        {
            if (!CanClose || !started.IsAfter(_failureShown))
                return;
        }

        Clear();
    }

    // Takes the line away now.
    public void Clear()
    {
        lock (_lock)
            RestartClock();
        Message = null;
    }

    // Takes a line away that is no longer true, when it is the one showing.
    public void Clear(string? message)
    {
        if (message is not null && Message == message)
            Clear();
    }

    // Stops the clock of the line now showing and starts one for the next. Called under the lock.
    private CancellationTokenSource RestartClock()
    {
        _clearCts.Cancel();
        _clearCts.Dispose();
        _clearCts = new CancellationTokenSource();
        return _clearCts;
    }

    private async Task ClearAfterAsync(int durationMs, CancellationTokenSource clock)
    {
        try
        {
            await Task.Delay(durationMs, clock.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // Another line came first
            return;
        }

        // The next line can come between the delay's end and here; its clock is another one
        lock (_lock)
        {
            if (!ReferenceEquals(_clearCts, clock))
                return;
        }

        Message = null;
    }

    // Stops a pending clear; the owner is going away. A line shown afterwards is harmless.
    public void Dispose()
    {
        lock (_lock)
            RestartClock();
    }
}
