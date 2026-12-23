using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PaperNexus.ViewModels;

// What the phone's Current tab shows in place of the picture.
public enum CurrentWallpaperState
{
    // There is a current wallpaper; its picture, title and heart are shown.
    Showing,

    // There are no pictures yet and a download is running.
    Downloading,

    // A download finished and there are still no pictures.
    DownloadFailed,

    // There are pictures but none is the wallpaper: on first open while the first one is
    // being set, or when setting it failed or is not allowed.
    NoWallpaper,
}

// The phone's Current tab: the current wallpaper, its title, the heart, and the Next and
// Random buttons, which change the wallpaper on both the home screen and the lock screen.
//
// On opening it shows the current wallpaper. When there is none, it makes one: with no
// pictures it downloads them, and with pictures it sets the next one in slideshow order, the
// same rule "Next" uses, without a tap. Every change of wallpaper made elsewhere (another copy
// of the tab after Android recreates the screen, the Gallery's set-as-current) arrives through
// WallpaperChanged, and a heart or delete made on another tab through the library's Changed.
//
// Delete removes the current wallpaper's picture from the phone (the view asks first) and
// sets the next one; after the last picture it downloads new ones.
//
// It lives as long as the process: a view built for a recreated screen attaches to it and
// finds the wallpaper and the confirmation line as they were (EnsureLoadedAsync does the
// first-open work once).
public partial class CurrentWallpaperViewModel : ObservableObject, IDisposable
{
    public const string DownloadingText = "No wallpapers yet. Downloading…";
    public const string DownloadFailedText = "Could not download wallpapers. Check your connection.";
    public const string NotAllowedText = "This phone does not allow apps to change the wallpaper.";
    public const string SlideshowFailedText = "The slideshow could not change the wallpaper. Tap Next to try again.";
    public const string AddedText = "Added to favorites.";
    public const string RemovedText = "Removed from favorites.";
    public const string DeleteQuestion = "Delete this wallpaper file from disk?";
    public const string DeletedText = "Wallpaper deleted.";
    public const string DeletedNoMoreText = "Wallpaper deleted. No more wallpapers.";

    private readonly ISettingsStore _settingsStore;
    private readonly IWallpaperLibrary _library;
    private readonly ISwitchWallpaper _switchWallpaper;
    private readonly IDownloadWallpapers _downloadWallpapers;
    private readonly IWallpaperApplier _wallpaperApplier;
    private readonly ILogger<CurrentWallpaperViewModel> _logger;
    private readonly EasterEggRequests _easterEggs;
    private readonly SynchronizationContext? _screenContext;
    private readonly IScheduledWorkFailures? _scheduledFailures;

    // True while this tab deletes its own picture, so the library's report of that delete
    // is not handled a second time.
    private bool _deleting;

    // True from creation until LoadAsync has decided what to show, and while a download or a
    // switch runs. Next and Random are dimmed meanwhile.
    private bool _isWorking = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShowing))]
    [NotifyPropertyChangedFor(nameof(IsDownloading))]
    [NotifyPropertyChangedFor(nameof(IsDownloadFailed))]
    [NotifyPropertyChangedFor(nameof(PlaceholderText))]
    [NotifyPropertyChangedFor(nameof(CanSwitch))]
    [NotifyPropertyChangedFor(nameof(CanFavorite))]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private CurrentWallpaperState _state = CurrentWallpaperState.NoWallpaper;

    // The source picture of the current wallpaper (the downloaded file, not the processed one).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFavorite))]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private string? _picturePath;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private bool _isFavorite;

    // False when the phone forbids changing the wallpaper; Next and Random then stay dimmed and
    // the view shows NotAllowedText, which is a lasting state and not the result of an action.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSwitch))]
    private bool _isSwitchingAllowed = true;

    // The failed slideshow run last told on the line, so each is told once and stays away once
    // the person has closed it.
    private DateTimeOffset? _slideshowFailureTold;

    // What the line says for that run. Null once a change made here has failed: that can say the
    // same words, and they are then the person's own failure, which the slideshow never takes away.
    private string? _slideshowFailureLine;

    public CurrentWallpaperViewModel(
        ISettingsStore settingsStore,
        IWallpaperLibrary library,
        ISwitchWallpaper switchWallpaper,
        IDownloadWallpapers downloadWallpapers,
        IWallpaperApplier wallpaperApplier,
        EasterEggRequests easterEggs,
        ILogger<CurrentWallpaperViewModel> logger,
        IScheduledWorkFailures? scheduledFailures = null)
    {
        _settingsStore = settingsStore.ThrowIfNull();
        _library = library.ThrowIfNull();
        _switchWallpaper = switchWallpaper.ThrowIfNull();
        _downloadWallpapers = downloadWallpapers.ThrowIfNull();
        _wallpaperApplier = wallpaperApplier.ThrowIfNull();
        _logger = logger.ThrowIfNull();
        _easterEggs = easterEggs.ThrowIfNull();
        _screenContext = SynchronizationContext.Current;
        _switchWallpaper.WallpaperChanged += OnWallpaperChanged;
        _library.Changed += OnLibraryChanged;
        _scheduledFailures = scheduledFailures;
        if (_scheduledFailures is not null)
            _scheduledFailures.Changed += OnScheduledFailuresChanged;
    }

    public bool IsShowing => State == CurrentWallpaperState.Showing;

    public bool IsDownloading => State == CurrentWallpaperState.Downloading;

    public bool IsDownloadFailed => State == CurrentWallpaperState.DownloadFailed;

    // The sentence in the picture's place while there is no picture.
    public string PlaceholderText => State switch
    {
        CurrentWallpaperState.Downloading => DownloadingText,
        CurrentWallpaperState.DownloadFailed => DownloadFailedText,
        _ => string.Empty,
    };

    // Next and Random work only with pictures to choose from, when the phone allows changing
    // the wallpaper, and while nothing else is running.
    public bool CanSwitch => IsWorking is false
        && IsSwitchingAllowed
        && State is CurrentWallpaperState.Showing or CurrentWallpaperState.NoWallpaper;

    // The heart acts on the current wallpaper, so it needs one.
    public bool CanFavorite => State == CurrentWallpaperState.Showing && !string.IsNullOrEmpty(PicturePath);

    // Delete acts on the current wallpaper, and waits while a switch or download runs.
    public bool CanDelete => CanFavorite && !IsWorking;

    // The line under the buttons: what a heart, a delete or a change came to, and a failed
    // slideshow change. A change that worked has no words; the new picture says it.
    public StatusLine Status { get; } = new();

    public bool IsWorking
    {
        get => _isWorking;
        private set
        {
            if (SetProperty(ref _isWorking, value))
            {
                OnPropertyChanged(nameof(CanSwitch));
                OnPropertyChanged(nameof(CanDelete));
            }
        }
    }

    // The first-open work, once per view model: a view attaching again after the screen was
    // recreated finds the tab already showing what it should.
    public Task EnsureLoadedAsync()
    {
        _loadTask ??= LoadAsync();
        return _loadTask;
    }

    private Task? _loadTask;

    // Decides what the tab shows.
    public async Task LoadAsync()
    {
        IsWorking = true;
        try
        {
            IsSwitchingAllowed = _wallpaperApplier.CanSetWallpaper;

            var settings = await _settingsStore.LoadAsync();
            var current = settings.CurrentWallpaperPath;
            if (!string.IsNullOrEmpty(current) && File.Exists(current))
            {
                await ShowWallpaperAsync(current);
                await ShowSlideshowFailureAsync();
                return;
            }

            // Before the attempt below, whose own failure is the newer one
            await ShowSlideshowFailureAsync();
            await MakeAWallpaperAsync(ActionStart.ByItself);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load the current wallpaper.");
            State = CurrentWallpaperState.NoWallpaper;
        }
        finally
        {
            IsWorking = false;
        }
    }

    // Changes the wallpaper to the next one in slideshow order.
    [RelayCommand]
    private Task Next() => SwitchAsync(_switchWallpaper.SwitchToNextAsync);

    // Changes the wallpaper to a random one.
    [RelayCommand]
    private Task Random() => SwitchAsync(_switchWallpaper.SwitchToRandomAsync);

    // Downloads again after a download that brought no pictures.
    [RelayCommand]
    private async Task TryAgain()
    {
        if (IsWorking)
            return;

        var started = ActionStart.Now();
        IsWorking = true;
        try
        {
            await MakeAWallpaperAsync(started);
        }
        finally
        {
            IsWorking = false;
        }
    }

    // Makes the current wallpaper a favorite, or clears it when it already is one, as the
    // heart shows it, and says which in the line under the buttons. The 1st, 10th, 25th, 50th
    // and 100th favorite play their easter egg instead of the line, as on the desktop.
    [RelayCommand]
    private async Task ToggleFavorite()
    {
        var path = PicturePath;
        if (!CanFavorite || path is null)
            return;

        var started = ActionStart.Now();
        var makeFavorite = !IsFavorite;
        try
        {
            var favoriteCount = await _library.SetFavoriteAsync(path, makeFavorite);
            IsFavorite = makeFavorite;
            var milestone = makeFavorite ? EasterEggShows.Favorite(favoriteCount) : null;
            if (milestone is not null)
            {
                _easterEggs.Request(milestone);
                Status.ActionWorked(started);
            }
            else
                Status.Show(makeFavorite ? AddedText : RemovedText, StatusTone.Success, started);
        }
        catch (Exception ex)
        {
            // The heart keeps showing what is saved
            _logger.LogError(ex, "Failed to update favorites for {Path}.", path);
            Status.ShowFailure(FailureSentences.FavoriteNotSaved(makeFavorite));
        }
    }

    // Deletes the current wallpaper's picture and sets the next one, as the desktop does.
    // The view has already asked. After the last picture the tab downloads new ones.
    [RelayCommand]
    private async Task Delete()
    {
        var path = PicturePath;
        if (!CanDelete || path is null)
            return;

        var started = ActionStart.Now();
        IsWorking = true;
        _deleting = true;
        // What went wrong after this is only that no next wallpaper was set
        var deleted = false;
        try
        {
            var outcome = await _library.DeleteAsync(path);
            deleted = true;
            if (outcome.SwitchedTo is not null)
            {
                await ShowWallpaperAsync(outcome.SwitchedTo);
                Status.Show($"Deleted and switched to: {Title}", StatusTone.Success, started);
                return;
            }

            // The shown picture was not the saved current one (or nothing was left): set the
            // next picture when there is one, otherwise download new ones
            if (await _switchWallpaper.HasWallpapersAsync())
            {
                Status.Show(DeletedText, StatusTone.Success, started);
                // Its failure takes that line's place, so it says the wallpaper is deleted too
                await SetWallpaperAsync(
                    _switchWallpaper.SwitchToNextAsync,
                    started,
                    ex => FailureSentences.WallpaperDelete(new NextWallpaperNotSetException(ex)));
                return;
            }

            Status.Show(DeletedNoMoreText, StatusTone.Success, started);
            PicturePath = null;
            Title = string.Empty;
            IsFavorite = false;
            await MakeAWallpaperAsync(started);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Deleting the wallpaper {Path} failed.", path);
            var sentence = deleted ? FailureSentences.WallpaperDeletedNextNotSet : FailureSentences.WallpaperDelete(ex);
            Status.ShowFailure(sentence);
        }
        finally
        {
            _deleting = false;
            IsWorking = false;
        }
    }

    // With no current wallpaper: downloads when there are no pictures, then sets the next
    // picture in slideshow order as the wallpaper. The tab shows the download sentences
    // while it has no pictures. started is the action it is part of, or ByItself.
    private async Task MakeAWallpaperAsync(ActionStart started)
    {
        var hasPictures = await _switchWallpaper.HasWallpapersAsync();
        if (!hasPictures)
        {
            State = CurrentWallpaperState.Downloading;
            try
            {
                await Task.Run(_downloadWallpapers.DownloadAllAsync);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Downloading the first wallpapers failed.");
            }

            hasPictures = await _switchWallpaper.HasWallpapersAsync();
            if (!hasPictures)
            {
                State = CurrentWallpaperState.DownloadFailed;
                return;
            }
        }

        State = CurrentWallpaperState.NoWallpaper;
        if (IsSwitchingAllowed)
            await SetWallpaperAsync(_switchWallpaper.SwitchToNextAsync, started, FailureSentences.WallpaperChange);
    }

    // Runs one switch from a button: Next and Random dim while it works, and the line says when
    // the phone did not take the new wallpaper.
    private async Task SwitchAsync(Func<Task<string?>> switchOperation)
    {
        if (!CanSwitch)
            return;

        var started = ActionStart.Now();
        IsWorking = true;
        try
        {
            var hadPicture = await SetWallpaperAsync(switchOperation, started, FailureSentences.WallpaperChange);
            // The pictures are gone (deleted by retention, or by hand): fetch new ones
            if (!hadPicture)
                await MakeAWallpaperAsync(started);
        }
        finally
        {
            IsWorking = false;
        }
    }

    // Sets a wallpaper with switchOperation and shows it. Returns false when there was
    // nothing to set; a failure shows its sentence and leaves the current wallpaper shown.
    private async Task<bool> SetWallpaperAsync(Func<Task<string?>> switchOperation, ActionStart started, Func<Exception, string> sentence)
    {
        try
        {
            var path = await Task.Run(switchOperation);
            if (path is null)
                return false;

            await ShowWallpaperAsync(path);
            Status.ActionWorked(started);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Changing the wallpaper failed.");
            _slideshowFailureLine = null;
            Status.ShowFailure(sentence(ex));
            return true;
        }
    }

    // Shows the picture, with its heart as the library has it.
    private async Task ShowWallpaperAsync(string path)
    {
        var picture = await _library.GetPictureAsync(path);
        PicturePath = path;
        Title = picture.Title;
        IsFavorite = picture.IsFavorite;
        State = CurrentWallpaperState.Showing;
    }

    // A wallpaper set anywhere in the app (another copy of this tab, after Android recreated
    // the screen) is shown here too. Raised on a background thread.
    private void OnWallpaperChanged(string path)
    {
        Dispatcher.UIThread.Post(() => _ = ShowChangedWallpaperAsync(path));
    }

    private async Task ShowChangedWallpaperAsync(string path)
    {
        try
        {
            await ShowWallpaperAsync(path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to show the changed wallpaper {Path}.", path);
        }
    }

    // A heart or delete made on another tab. A heart on this picture changes this heart. The
    // picture deleted elsewhere is replaced by the library's switch to the next one, which
    // arrives through WallpaperChanged; when no picture is left, the tab downloads new ones.
    // Raised on a background thread; applied on the screen's thread.
    private void OnLibraryChanged(LibraryChange change)
    {
        if (_screenContext is null)
        {
            _ = ApplyLibraryChangeAsync(change);
            return;
        }

        _screenContext.Post(_ => _ = ApplyLibraryChangeAsync(change), null);
    }

    private async Task ApplyLibraryChangeAsync(LibraryChange change)
    {
        var isThisPicture = change.Path is not null && PicturePath is not null
            && change.Path.Equals(PicturePath, StringComparison.OrdinalIgnoreCase);
        if (!isThisPicture)
            return;

        try
        {
            switch (change.Kind)
            {
                case LibraryChangeKind.Favorited:
                case LibraryChangeKind.Unfavorited:
                    IsFavorite = change.Kind == LibraryChangeKind.Favorited;
                    break;
                case LibraryChangeKind.Deleted when !_deleting && !IsWorking:
                    if (await _switchWallpaper.HasWallpapersAsync())
                        return;
                    IsWorking = true;
                    try
                    {
                        PicturePath = null;
                        Title = string.Empty;
                        IsFavorite = false;
                        await MakeAWallpaperAsync(ActionStart.ByItself);
                    }
                    finally
                    {
                        IsWorking = false;
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Showing a change to {Path} failed.", change.Path);
        }
    }

    // A failed background slideshow change shows on the line, in the words for whether the phone had
    // already changed (issue #280), and stays as every failure does; the
    // next change that works takes it away too (IScheduledWorkFailures, issue #203 step 5).
    private async Task ShowSlideshowFailureAsync()
    {
        if (_scheduledFailures is null)
            return;
        try
        {
            var failure = await _scheduledFailures.SlideshowChangeFailureAsync();
            if (failure is null)
            {
                Status.Clear(_slideshowFailureLine);
                _slideshowFailureLine = null;
                _slideshowFailureTold = null;
                return;
            }

            // Changed is raised for the downloads too, so this can be the run already told. On a
            // phone that forbids changes, the lasting line says why.
            if (_slideshowFailureTold == failure.StartedAt || !IsSwitchingAllowed)
                return;
            _slideshowFailureTold = failure.StartedAt;
            _slideshowFailureLine = failure.WallpaperChanged ? FailureSentences.WallpaperChangedNotSaved : SlideshowFailedText;
            Status.ShowFailure(_slideshowFailureLine);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the last background slideshow change failed.");
        }
    }

    // Raised on a background thread; applied on the screen's thread once the tab has loaded.
    private void OnScheduledFailuresChanged()
    {
        if (_loadTask is null)
            return;
        if (_screenContext is null)
        {
            _ = ShowSlideshowFailureAsync();
            return;
        }

        _screenContext.Post(_ => _ = ShowSlideshowFailureAsync(), null);
    }

    // Stops listening to the switcher, the library and the background work, which outlive
    // this tab.
    public void Dispose()
    {
        _switchWallpaper.WallpaperChanged -= OnWallpaperChanged;
        _library.Changed -= OnLibraryChanged;
        if (_scheduledFailures is not null)
            _scheduledFailures.Changed -= OnScheduledFailuresChanged;
        Status.Dispose();
    }
}
