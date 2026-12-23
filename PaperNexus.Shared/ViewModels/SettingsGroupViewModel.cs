using CommunityToolkit.Mvvm.ComponentModel;

namespace PaperNexus.ViewModels;

// One group of settings on a settings screen (Download, Slideshow, the title, Debug mode, the
// desktop's own). Both devices' screens use the same groups, so each rule is written once.
//
// A group shows the settings it owns and saves only those: every change is written through
// ISettingsStore.UpdateAsync, which hands it the latest saved settings, and the group sets its
// own fields on them and nothing else. A screen that shows fewer groups (the phone) therefore
// can never write a setting it does not show.
//
// Changes made in quick succession (typing a number, a cron expression) are saved once, half a
// second after the last one, as the desktop window always has. Each save reports a line for
// the screen's status line.
public abstract class SettingsGroupViewModel : ObservableObject
{
    public const string SavedText = "Settings saved.";

    // How long a group waits after a change before saving it.
    internal const int SaveDelayMs = 500;

    private readonly object _saveLock = new();
    private CancellationTokenSource _saveCts = new();
    private bool _hasPendingSave;
    // The save the group started last, so an exit can wait for a save already under way.
    private Task _lastSave = Task.CompletedTask;
    private bool _isLoading;

    // Set while a save is being captured when part of it was refused; that save then shows
    // the refusal instead of "Settings saved.".
    private bool _refusedPart;

    // When the newest change waiting to be saved was made.
    private ActionStart? _changed;

    protected SettingsGroupViewModel(ISettingsStore settingsStore, ILogger logger)
    {
        Store = settingsStore.ThrowIfNull();
        Logger = logger.ThrowIfNull();
    }

    protected ISettingsStore Store { get; }

    // Where a failure's detail goes; the screen shows only its sentence (FailureSentences).
    protected ILogger Logger { get; }

    // A line for the screen's status line; raised on the thread that made the change.
    public event Action<SettingsStatus>? StatusReported;

    // True while the group is filling its fields from the saved settings; a change made then is
    // not the person's and is not saved.
    protected bool IsLoading => _isLoading;

    // Fills the group from settings the screen read once for all its groups.
    public void Load(WallpaperNexusSettings settings)
    {
        settings.ThrowIfNull();
        _isLoading = true;
        try
        {
            ReadFrom(settings);
        }
        finally
        {
            _isLoading = false;
        }
    }

    // Reads the saved settings and fills the group.
    public async Task LoadAsync()
    {
        var settings = await Store.LoadAsync();
        Load(settings);
    }

    // Sets the group's fields from the saved settings.
    protected abstract void ReadFrom(WallpaperNexusSettings settings);

    // Reads the group's values here, on the screen's thread, and returns the change that sets
    // them on the latest settings under the store's lock. Returns null when nothing can be
    // saved. A value that cannot be saved is left out of the change and reported through
    // ReportRefusal.
    protected abstract Action<WallpaperNexusSettings>? CaptureChange();

    // Saves the group half a second after the last change. Ignored while loading. A change that
    // also does something at once (Run on startup) passes when it started, so its save does not
    // take that something's failure off the line.
    protected void SaveSoon(ActionStart? started = null)
    {
        if (_isLoading)
            return;
        _changed = started ?? ActionStart.Now();
        _ = SaveAfterDelayAsync();
    }

    // Cancels any waiting save and starts the wait again; only the save that waits out the
    // whole delay writes.
    private async Task SaveAfterDelayAsync()
    {
        CancellationTokenSource cts;
        lock (_saveLock)
        {
            _saveCts.Cancel();
            _saveCts.Dispose();
            cts = new CancellationTokenSource();
            _saveCts = cts;
            _hasPendingSave = true;
        }

        try
        {
            await Task.Delay(SaveDelayMs, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (_saveLock)
            _hasPendingSave = false;
        await StartSave();
    }

    // Starts a save and keeps it as the group's last.
    private Task StartSave()
    {
        var save = SaveNowAsync();
        lock (_saveLock)
            _lastSave = save;
        return save;
    }

    // Writes the group's settings now and reports the result.
    public async Task SaveNowAsync()
    {
        var started = _changed ?? ActionStart.Now();
        _changed = null;
        try
        {
            _refusedPart = false;
            var change = CaptureChange();
            var refused = _refusedPart;
            if (change is null)
                return;
            await Store.UpdateAsync(change);
            if (!refused)
                Report(SavedText, StatusTone.Success, started);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Saving the settings failed.");
            ReportFailure(FailureSentences.SettingsNotSaved);
        }
    }

    // Saves a change still waiting for its delay at once (the screen is closing, or the app is
    // exiting), so nothing the person changed is lost, and stops waiting. The task completes
    // once that save and any save already under way are written; the app's exit waits for it
    // before ending the process (issue #236).
    public Task FlushAsync()
    {
        bool pending;
        Task lastSave;
        lock (_saveLock)
        {
            pending = _hasPendingSave;
            _hasPendingSave = false;
            _saveCts.Cancel();
            lastSave = _lastSave;
        }

        if (!pending)
            return lastSave;
        var save = StartSave();
        return Task.WhenAll(lastSave, save);
    }

    // A value the person entered that cannot be saved: the line says why, and this save does
    // not say "Settings saved.".
    protected void ReportRefusal(string text)
    {
        _refusedPart = true;
        ReportFailure(text);
    }

    // What did not work; it stays on the line until the person acts (StatusLine).
    protected void ReportFailure(string text) => StatusReported?.Invoke(SettingsStatus.Failure(text));

    // An action that worked and shows its result elsewhere, so it has no line of its own.
    protected void ReportWorked(ActionStart started) => StatusReported?.Invoke(SettingsStatus.Worked(started));

    protected void Report(string text, StatusTone tone, ActionStart started, int durationMs = StatusLine.DurationMs)
    {
        var status = new SettingsStatus(text, tone, started, durationMs);
        StatusReported?.Invoke(status);
    }
}
