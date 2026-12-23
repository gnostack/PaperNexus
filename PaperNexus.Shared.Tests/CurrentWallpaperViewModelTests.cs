using Microsoft.Extensions.Logging.Abstractions;
using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// The phone's Current tab: what it shows on opening, after a download, and around Next,
// Random and the heart. The switcher and downloader are stand-ins that act on a real folder
// and a real settings store, so the tab reads the same files it would on the phone.
public class CurrentWallpaperViewModelTests : IDisposable
{
    private readonly string _wallpaperDir;
    private readonly SettingsStore _store;
    private readonly FakeSwitcher _switcher;
    private readonly FakeDownloader _downloader;
    private readonly FakeWallpaperApplier _applier = new();
    private readonly WallpaperLibrary _library;
    private readonly EasterEggRequests _eggs = new();

    // A favorite saved before the test, so the heart under test makes the second one, which is
    // no milestone and shows the ordinary line.
    private const string EarlierFavorite = "/elsewhere/earlier.png";

    public CurrentWallpaperViewModelTests()
    {
        _wallpaperDir = Path.Combine(Path.GetTempPath(), $"PaperNexus_Current_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_wallpaperDir);
        _store = TestHelpers.CreateSettingsStore();
        _switcher = new FakeSwitcher(_store, _wallpaperDir);
        _downloader = new FakeDownloader(_wallpaperDir);
        _library = TestHelpers.CreateLibrary(_store, _switcher);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_wallpaperDir)) Directory.Delete(_wallpaperDir, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_store);
    }

    private CurrentWallpaperViewModel CreateViewModel(IScheduledWorkFailures? failures = null)
    {
        var viewModel = TestHelpers.WithoutSynchronizationContext(
            () => new CurrentWallpaperViewModel(_store, _library, _switcher, _downloader, _applier, _eggs, NullLogger<CurrentWallpaperViewModel>.Instance, failures));
        return viewModel;
    }

    // --- A failed background slideshow change (issue #203, step 5) ---

    [Fact]
    public async Task AFailedBackgroundChange_ShowsTheRedLineWhenTheTabOpens()
    {
        var path = AddPicture("a.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        var failures = new FakeScheduledFailures { SlideshowFailed = true };
        using var viewModel = CreateViewModel(failures);

        await viewModel.EnsureLoadedAsync();

        Assert.Equal("The slideshow could not change the wallpaper. Tap Next to try again.", viewModel.Status.Message);
        Assert.True(viewModel.Status.CanClose);
    }

    // The phone shows the new wallpaper; only the save failed (issue #280). The next change that
    // works takes the line away.
    [Fact]
    public async Task ABackgroundChangeThatWasNotSaved_SaysTheWallpaperChanged_UntilAChangeWorks()
    {
        var path = AddPicture("a.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        var failures = new FakeScheduledFailures { SlideshowFailed = true, SlideshowChangedNotSaved = true };
        using var viewModel = CreateViewModel(failures);

        await viewModel.EnsureLoadedAsync();

        Assert.Equal("Wallpaper changed, but your settings could not be saved. Check your free space and try again.", viewModel.Status.Message);
        Assert.True(viewModel.Status.CanClose);

        failures.SlideshowFailed = false;
        failures.RaiseChanged();

        await WaitUntilAsync(() => viewModel.Status.Message is null);
    }

    // Next can fail in the same words. That line is the person's, so neither a scheduled download's
    // news nor a background change that works takes it away.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APersonsOwnUnsavedChange_Stays_WhenTheSlideshowHasNoFailure(bool slideshowFailedFirst)
    {
        var path = AddPicture("a.png");
        AddPicture("b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: path);
        var failures = new FakeScheduledFailures { SlideshowFailed = slideshowFailedFirst, SlideshowChangedNotSaved = true };
        using var viewModel = CreateViewModel(failures);
        await viewModel.EnsureLoadedAsync();
        _switcher.NotSaved = true;
        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.Equal(FailureSentences.WallpaperChangedNotSaved, viewModel.Status.Message);

        failures.SlideshowFailed = false;
        failures.RaiseChanged();
        await Task.Delay(100);

        Assert.Equal(FailureSentences.WallpaperChangedNotSaved, viewModel.Status.Message);
    }

    [Fact]
    public async Task NoFailedBackgroundChange_ShowsNoLine()
    {
        var path = AddPicture("a.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        using var viewModel = CreateViewModel(new FakeScheduledFailures());

        await viewModel.EnsureLoadedAsync();

        Assert.Null(viewModel.Status.Message);
    }

    [Fact]
    public async Task TheLine_GoesWhenAChangeWorks()
    {
        var path = AddPicture("a.png");
        AddPicture("b.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        var failures = new FakeScheduledFailures { SlideshowFailed = true };
        using var viewModel = CreateViewModel(failures);
        await viewModel.EnsureLoadedAsync();

        // A background change that worked clears the fact
        failures.SlideshowFailed = false;
        failures.RaiseChanged();

        await WaitUntilAsync(() => viewModel.Status.Message is null);
    }

    [Fact]
    public async Task Next_TakesTheLineAway()
    {
        var path = AddPicture("a.png");
        AddPicture("b.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        using var viewModel = CreateViewModel(new FakeScheduledFailures { SlideshowFailed = true });
        await viewModel.EnsureLoadedAsync();

        await viewModel.NextCommand.ExecuteAsync(null);

        Assert.Null(viewModel.Status.Message);
    }

    // The background work also raises Changed for the downloads, which is no news about changes.
    [Fact]
    public async Task TheLine_OnceClosed_StaysAwayForThatRun_AndComesBackForTheNextFailedOne()
    {
        var path = AddPicture("a.png");
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = path);
        var failures = new FakeScheduledFailures { SlideshowFailed = true };
        using var viewModel = CreateViewModel(failures);
        await viewModel.EnsureLoadedAsync();
        viewModel.Status.Clear();

        failures.RaiseChanged();
        await Task.Delay(100);
        Assert.False(viewModel.Status.IsShown);

        failures.FailedRunAt = failures.FailedRunAt.AddHours(1);
        failures.RaiseChanged();

        await WaitUntilAsync(() => viewModel.Status.Message == CurrentWallpaperViewModel.SlideshowFailedText);
    }

    // The attempt made on opening is newer than the slideshow's failure.
    [Fact]
    public async Task Load_TheFirstWallpaperIsRefused_SaysThat_OverAnEarlierSlideshowFailure()
    {
        AddPicture("a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);
        _switcher.Refuses = true;
        using var viewModel = CreateViewModel(new FakeScheduledFailures { SlideshowFailed = true });

        await viewModel.LoadAsync();

        Assert.Equal(FailureSentences.WallpaperNotChanged, viewModel.Status.Message);
    }

    // One line (issue #278): a heart that works takes the place of a change that failed, and the
    // other way round.
    [Fact]
    public async Task AFailedChange_IsReplacedByAHeartThatWorks()
    {
        var path = AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: path);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.Add(EarlierFavorite));
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        _switcher.Refuses = true;
        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.Equal(FailureSentences.WallpaperNotChanged, viewModel.Status.Message);

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.Equal("Added to favorites.", viewModel.Status.Message);
        Assert.True(viewModel.Status.IsSuccess);

        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.Equal(FailureSentences.WallpaperNotChanged, viewModel.Status.Message);
    }

    // A change already running when a heart fails works without taking the heart's failure away.
    [Fact]
    public async Task AFailedHeart_StaysWhenAnEarlierChangeWorks_AndALaterOneTakesItAway()
    {
        var path = AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: path);
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        _switcher.Gate = new TaskCompletionSource();
        var change = viewModel.NextCommand.ExecuteAsync(null);
        var failure = FailureSentences.FavoriteNotSaved(adding: true);
        viewModel.Status.ShowFailure(failure);

        _switcher.Gate.SetResult();
        await change;
        Assert.Equal("Two", viewModel.Title);
        Assert.Equal(failure, viewModel.Status.Message);

        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.False(viewModel.Status.IsShown);
    }

    // The shown picture is not the saved current one, so the tab itself sets the next: the one
    // line says both halves.
    [Fact]
    public async Task Delete_ThenTheNextIsRefused_SaysTheWallpaperIsDeleted()
    {
        var one = AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: one);
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        await _store.UpdateAsync(s => s.CurrentWallpaperPath = string.Empty);
        _switcher.Refuses = true;

        await viewModel.DeleteCommand.ExecuteAsync(null);

        Assert.False(File.Exists(one));
        Assert.Equal(FailureSentences.WallpaperDeletedNextNotSet, viewModel.Status.Message);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition was not reached.");
            await Task.Delay(10);
        }
    }

    private string AddPicture(string name)
    {
        var path = Path.Combine(_wallpaperDir, name);
        TestHelpers.CreateSmallPng(path);
        return path;
    }

    // Opening with a current wallpaper shows it, its title and its heart.
    [Fact]
    public async Task Load_WithACurrentWallpaper_ShowsIt()
    {
        var current = AddPicture("Mountain Lake - abc123.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: current);
        var settings = await _store.LoadAsync();
        settings.FavoriteWallpapers.Add(current);
        await _store.WriteAsync(settings);
        using var viewModel = CreateViewModel();

        await viewModel.LoadAsync();

        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
        Assert.Equal(current, viewModel.PicturePath);
        Assert.Equal("Mountain Lake", viewModel.Title);
        Assert.True(viewModel.IsFavorite);
        Assert.True(viewModel.CanSwitch);
        Assert.True(viewModel.CanFavorite);
        Assert.False(viewModel.Status.IsShown);
        Assert.Equal(0, _switcher.Switches);
    }

    // First open with no pictures: the tab says it is downloading, with Next and Random dimmed,
    // and once pictures arrive it sets the next one in slideshow order without a tap.
    [Fact]
    public async Task Load_NoPictures_DownloadsThenSetsTheFirstWallpaper()
    {
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);
        var gate = new TaskCompletionSource();
        _downloader.Gate = gate;
        _downloader.PicturesToAdd = ["First - a.png", "Second - b.png"];
        using var viewModel = CreateViewModel();

        var loading = viewModel.LoadAsync();
        await WaitUntil(() => viewModel.State == CurrentWallpaperState.Downloading);

        Assert.Equal(CurrentWallpaperViewModel.DownloadingText, viewModel.PlaceholderText);
        Assert.False(viewModel.CanSwitch);
        Assert.False(viewModel.CanFavorite);
        gate.SetResult();
        await loading;

        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
        Assert.Equal(1, _switcher.NextSwitches);
        Assert.Equal(Path.Combine(_wallpaperDir, "First - a.png"), viewModel.PicturePath);
        Assert.Equal("First", viewModel.Title);
        Assert.True(viewModel.CanSwitch);
    }

    // A download that brings no pictures shows the failure sentence with Try again; Try again
    // downloads and then sets the first wallpaper.
    [Fact]
    public async Task Load_DownloadBringsNothing_ShowsTheFailureAndTryAgainRecovers()
    {
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);
        _downloader.Fails = true;
        using var viewModel = CreateViewModel();

        await viewModel.LoadAsync();

        Assert.Equal(CurrentWallpaperState.DownloadFailed, viewModel.State);
        Assert.True(viewModel.IsDownloadFailed);
        Assert.Equal(CurrentWallpaperViewModel.DownloadFailedText, viewModel.PlaceholderText);
        Assert.False(viewModel.CanSwitch);

        _downloader.Fails = false;
        _downloader.PicturesToAdd = ["Arrived - a.png"];
        await viewModel.TryAgainCommand.ExecuteAsync(null);

        Assert.Equal(2, _downloader.Downloads);
        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
        Assert.Equal("Arrived", viewModel.Title);
    }

    // Pictures but no current wallpaper (the current one was deleted): the next one is set.
    [Fact]
    public async Task Load_PicturesButNoCurrent_SetsTheNextWithoutDownloading()
    {
        AddPicture("Only - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: Path.Combine(_wallpaperDir, "gone.png"));
        using var viewModel = CreateViewModel();

        await viewModel.LoadAsync();

        Assert.Equal(0, _downloader.Downloads);
        Assert.Equal(1, _switcher.NextSwitches);
        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
    }

    // Next and Random both dim while either works, then the new wallpaper is shown.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NextOrRandom_DimsBothWhileWorking_ThenShowsTheNewWallpaper(bool next)
    {
        var first = AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: first);
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        var gate = new TaskCompletionSource();
        _switcher.Gate = gate;

        var command = next ? viewModel.NextCommand.ExecuteAsync(null) : viewModel.RandomCommand.ExecuteAsync(null);
        await WaitUntil(() => viewModel.IsWorking);

        Assert.False(viewModel.CanSwitch);
        Assert.Equal("One", viewModel.Title);
        gate.SetResult();
        await command;

        Assert.True(viewModel.CanSwitch);
        Assert.Equal("Two", viewModel.Title);
        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
    }

    // A change the phone does not take shows the red line, keeps the current wallpaper shown,
    // and the buttons work again at once.
    [Fact]
    public async Task Next_Fails_ShowsTheRedLineAndTheButtonsWorkAgain()
    {
        var first = AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: first);
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        _switcher.Refuses = true;

        await viewModel.NextCommand.ExecuteAsync(null);

        Assert.Equal(FailureSentences.WallpaperNotChanged, viewModel.Status.Message);
        Assert.True(viewModel.Status.CanClose);
        Assert.Equal("One", viewModel.Title);
        Assert.True(viewModel.CanSwitch);

        // The next change that works takes it away
        _switcher.Refuses = false;
        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.False(viewModel.Status.IsShown);
        Assert.Equal("Two", viewModel.Title);
    }

    // On a phone that forbids changing the wallpaper the view shows its lasting sentence, Next and
    // Random stay dimmed and the first wallpaper is not attempted. Nothing on the status line can
    // be closed, and a failed slideshow change adds nothing to it.
    [Fact]
    public async Task Load_ChangesNotAllowed_IsAStateAndKeepsTheButtonsDimmed()
    {
        AddPicture("One - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);
        _applier.CanSetWallpaper = false;
        using var viewModel = CreateViewModel(new FakeScheduledFailures { SlideshowFailed = true });

        await viewModel.LoadAsync();

        Assert.False(viewModel.IsSwitchingAllowed);
        Assert.False(viewModel.Status.IsShown);
        Assert.False(viewModel.CanSwitch);
        Assert.Equal(0, _switcher.Switches);
        Assert.Equal(CurrentWallpaperState.NoWallpaper, viewModel.State);
    }

    // The heart fills in and saves the favorite; tapping again clears both.
    [Fact]
    public async Task ToggleFavorite_FillsAndClearsTheHeartAndTheSavedFavorite()
    {
        var current = AddPicture("One - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: current);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.Add(EarlierFavorite));
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsFavorite);
        Assert.Equal("Added to favorites.", viewModel.Status.Message);
        Assert.True(viewModel.Status.IsSuccess);
        Assert.Contains(current, (await _store.LoadAsync()).FavoriteWallpapers);

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsFavorite);
        Assert.Equal("Removed from favorites.", viewModel.Status.Message);
        Assert.DoesNotContain(current, (await _store.LoadAsync()).FavoriteWallpapers);
    }

    // The 1st, 10th, 25th, 50th and 100th favorite play their easter egg instead of "Added to
    // favorites.", as on the desktop; removing one never does.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(9, true)]
    [InlineData(24, true)]
    [InlineData(49, true)]
    [InlineData(99, true)]
    [InlineData(100, false)]
    public async Task ToggleFavorite_AMilestonePlaysItsEggInsteadOfTheLine(int earlier, bool isMilestone)
    {
        var current = AddPicture("One - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: current);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.AddRange(Enumerable.Range(0, earlier).Select(i => $"/elsewhere/{i}.png")));
        var requested = new List<EasterEggShow>();
        _eggs.Requested += requested.Add;
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsFavorite);
        if (isMilestone)
        {
            var show = Assert.Single(requested);
            Assert.Equal(EasterEggCatalog.Favorites, show.Id);
            Assert.Equal(EasterEggs.FavoriteMilestoneMessage(earlier + 1), show.Message);
            Assert.False(viewModel.Status.IsShown);
        }
        else
        {
            Assert.Empty(requested);
            Assert.Equal("Added to favorites.", viewModel.Status.Message);
        }

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.Equal("Removed from favorites.", viewModel.Status.Message);
        Assert.True(requested.Count <= 1);
    }

    // The view model outlives the screen: a view built for a recreated screen calls
    // EnsureLoadedAsync again and finds the wallpaper as it was, without the first-open work
    // (here, setting a wallpaper) running a second time.
    [Fact]
    public async Task EnsureLoaded_ASecondViewAttaching_DoesNotRedoTheFirstOpen()
    {
        AddPicture("One - a.png");
        AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.Add(EarlierFavorite));
        using var viewModel = CreateViewModel();

        await viewModel.EnsureLoadedAsync();
        var shown = viewModel.PicturePath;
        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);
        await viewModel.EnsureLoadedAsync();

        Assert.Equal(1, _switcher.Switches);
        Assert.Equal(shown, viewModel.PicturePath);
        Assert.Equal("Added to favorites.", viewModel.Status.Message);
    }

    // Delete removes the picture (and its favorite) and sets the next one, saying which.
    [Fact]
    public async Task Delete_SetsTheNextWallpaper_AndSaysWhich()
    {
        var one = AddPicture("One - a.png");
        var two = AddPicture("Two - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: one);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.Add(one));
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();
        Assert.True(viewModel.CanDelete);

        await viewModel.DeleteCommand.ExecuteAsync(null);

        Assert.False(File.Exists(one));
        Assert.Equal(two, viewModel.PicturePath);
        Assert.Equal("Two", viewModel.Title);
        Assert.Equal("Deleted and switched to: Two", viewModel.Status.Message);
        Assert.Empty((await _store.LoadAsync()).FavoriteWallpapers);
        Assert.True(viewModel.CanDelete);
        Assert.True(viewModel.CanSwitch);
    }

    // After the last picture the tab says so and downloads new ones, then shows the first.
    [Fact]
    public async Task Delete_TheLastPicture_DownloadsNewOnes()
    {
        var only = AddPicture("Only - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: only);
        _downloader.PicturesToAdd = ["Fresh - f.png"];
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();

        await viewModel.DeleteCommand.ExecuteAsync(null);

        Assert.Equal("Wallpaper deleted. No more wallpapers.", viewModel.Status.Message);
        Assert.Equal(1, _downloader.Downloads);
        Assert.Equal(CurrentWallpaperState.Showing, viewModel.State);
        Assert.Equal(Path.Combine(_wallpaperDir, "Fresh - f.png"), viewModel.PicturePath);
    }

    // A heart set on another tab shows on this one.
    [Fact]
    public async Task HeartSetOnAnotherTab_ShowsHere()
    {
        var current = AddPicture("One - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: current);
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();

        await _library.SetFavoriteAsync(current, true);
        await WaitUntil(() => viewModel.IsFavorite);

        await _library.SetFavoriteAsync(current, false);
        await WaitUntil(() => !viewModel.IsFavorite);
    }

    // The current picture deleted from the Gallery when it was the last one: the tab
    // downloads new pictures rather than showing a deleted one.
    [Fact]
    public async Task LastPictureDeletedOnAnotherTab_DownloadsNewOnes()
    {
        var only = AddPicture("Only - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir, currentWallpaperPath: only);
        _downloader.PicturesToAdd = ["Fresh - f.png"];
        using var viewModel = CreateViewModel();
        await viewModel.LoadAsync();

        await _library.DeleteAsync(only);
        await WaitUntil(() => _downloader.Downloads == 1 && viewModel.State == CurrentWallpaperState.Showing);

        Assert.Equal(Path.Combine(_wallpaperDir, "Fresh - f.png"), viewModel.PicturePath);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition was not reached.");
            await Task.Delay(10);
        }
    }

    // Switches in alphabetical order through the folder's pictures, recording the current one
    // in the settings as the real switcher does.
    private sealed class FakeSwitcher : ISwitchWallpaper
    {
        private readonly ISettingsStore _store;
        private readonly string _folder;

        public FakeSwitcher(ISettingsStore store, string folder)
        {
            _store = store;
            _folder = folder;
        }

        public event Action<string>? WallpaperChanged;

        public bool IsSwitching => false;

        public TaskCompletionSource? Gate { get; set; }
        public bool Refuses { get; set; }
        // The device takes the wallpaper but the settings cannot be saved
        public bool NotSaved { get; set; }
        public int Switches { get; private set; }
        public int NextSwitches { get; private set; }

        public Task<string?> SwitchToNextAsync()
        {
            NextSwitches++;
            return SwitchAsync();
        }

        public Task<string?> SwitchToRandomAsync() => SwitchAsync();

        public Task<string?> SwitchToSpecificAsync(string path) => SwitchAsync();

        public Task<bool> HasWallpapersAsync() => Task.FromResult(Pictures().Count > 0);

        private List<string> Pictures() => Directory.GetFiles(_folder, "*.png").Order().ToList();

        private async Task<string?> SwitchAsync()
        {
            Switches++;
            if (Gate is not null)
                await Gate.Task;
            var pictures = Pictures();
            if (pictures.Count == 0)
                return null;
            var settings = await _store.LoadAsync();
            var index = pictures.IndexOf(settings.CurrentWallpaperPath);
            var next = pictures[(index + 1) % pictures.Count];
            if (NotSaved)
                throw new WallpaperNotSavedException(new IOException("The disk is full."));
            if (Refuses)
                throw new WallpaperRefusedException(next);
            await _store.UpdateAsync(latest => latest.CurrentWallpaperPath = next);
            WallpaperChanged?.Invoke(next);
            return next;
        }
    }

    // Adds the given pictures to the folder when a download runs, or adds nothing when it
    // fails.
    private sealed class FakeDownloader : IDownloadWallpapers
    {
        // No test here runs the scheduled download
        public Task<DownloadOutcome> DownloadDueAsync() =>
            throw new NotSupportedException("The scheduled download is not part of this test.");

        private readonly string _folder;

        public FakeDownloader(string folder)
        {
            _folder = folder;
        }

        public TaskCompletionSource? Gate { get; set; }
        public bool Fails { get; set; }
        public string[] PicturesToAdd { get; set; } = [];
        public int Downloads { get; private set; }

        // This stand-in never reports a finished run.
        public event Action? WallpapersDownloaded { add { } remove { } }

        public async Task<DownloadOutcome> DownloadAllAsync()
        {
            Downloads++;
            if (Gate is not null)
                await Gate.Task;
            if (Fails)
                return new DownloadOutcome(1, 1);
            foreach (var name in PicturesToAdd)
                TestHelpers.CreateSmallPng(Path.Combine(_folder, name));
            return new DownloadOutcome(1, 0);
        }
    }
}
