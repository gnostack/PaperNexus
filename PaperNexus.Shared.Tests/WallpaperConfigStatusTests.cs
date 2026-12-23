using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// What takes a failure off the desktop's status bar, and that a button works again as soon as its
// action is over (issue #278).
public class WallpaperConfigStatusTests : IDisposable
{
    private const string NotAdded = "✗ Could not add the wallpaper to your favorites. Check your free space and try again.";

    private readonly string _folder;
    private readonly SettingsStore _realStore;
    private readonly TestDataFolder _data = new();
    private readonly FailingStore _store;
    private readonly GatedDownloads _downloads = new();
    private readonly GatedUpdates _updates = new();

    public WallpaperConfigStatusTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"PaperNexus_Status_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        _realStore = TestHelpers.CreateSettingsStore();
        _store = new FailingStore(_realStore);
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_realStore);
        _data.Dispose();
    }

    private async Task<WallpaperConfigViewModel> OpenWindowAsync()
    {
        var picture = Path.Combine(_folder, "A - a.png");
        TestHelpers.CreateSmallPng(picture);
        await TestHelpers.WriteSettingsAsync(_realStore, _folder, currentWallpaperPath: picture);
        var vm = TestHelpers.CreateViewModel(_store, _data, downloader: _downloads, updates: _updates);
        await vm.LoadAsync();
        await vm.LoadGalleryCommand.ExecuteAsync(null);
        return vm;
    }

    // Hearts the current wallpaper while the settings cannot be saved.
    private async Task FailToAddAsync(WallpaperConfigViewModel vm)
    {
        _store.UpdatesBeforeFailing = 0;
        await vm.ToggleFavoriteCommand.ExecuteAsync(null);
        _store.UpdatesBeforeFailing = null;
        Assert.Equal(NotAdded, vm.Status.MarkedMessage);
    }

    [Fact]
    public async Task ADownloadAlreadyUnderWay_FinishesWithoutTakingTheFailureAway()
    {
        var vm = await OpenWindowAsync();
        var download = vm.DownloadNowCommand.ExecuteAsync(null);
        Assert.Equal("Downloading wallpapers...", vm.Status.MarkedMessage);
        await FailToAddAsync(vm);

        _downloads.Finish();
        await download;

        Assert.Equal(NotAdded, vm.Status.MarkedMessage);

        await vm.DownloadNowCommand.ExecuteAsync(null);

        Assert.Equal("✓ Download complete.", vm.Status.MarkedMessage);
        vm.Cleanup();
    }

    [Fact]
    public async Task OpeningTheGalleryLeavesTheFailure_AndRefreshTakesItAway()
    {
        var vm = await OpenWindowAsync();
        await FailToAddAsync(vm);

        await vm.LoadGalleryCommand.ExecuteAsync(ActionStart.ByItself);
        Assert.Equal(NotAdded, vm.Status.MarkedMessage);

        await vm.LoadGalleryCommand.ExecuteAsync(null);
        Assert.Equal("✓ 1 image loaded.", vm.Status.MarkedMessage);
        vm.Cleanup();
    }

    [Fact]
    public async Task OpeningTheGalleryTakesAwayAnEarlierFailureToListIt()
    {
        var vm = await OpenWindowAsync();
        vm.Status.ShowFailure(FailureSentences.GalleryNotListedCheckFolder);

        await vm.LoadGalleryCommand.ExecuteAsync(ActionStart.ByItself);

        Assert.Equal("✓ 1 image loaded.", vm.Status.MarkedMessage);
        vm.Cleanup();
    }

    // The card's heart is its own confirmation on the desktop, so no line replaces the failure.
    [Fact]
    public async Task AGalleryHeartThatWorksTakesAnEarlierFailureAway()
    {
        var vm = await OpenWindowAsync();
        await FailToAddAsync(vm);

        await vm.GalleryItems[0].ToggleFavoriteCommand.ExecuteAsync(null);

        Assert.True(vm.GalleryItems[0].IsFavorite);
        Assert.Equal(string.Empty, vm.Status.MarkedMessage);
        vm.Cleanup();
    }

    [Fact]
    public async Task AButtonIsOffWhileItsActionRuns_AndOnAgainWithItsLineStillShowing()
    {
        var vm = await OpenWindowAsync();
        var download = vm.DownloadNowCommand.ExecuteAsync(null);
        Assert.False(vm.DownloadNowCommand.CanExecute(null));

        _downloads.Finish();
        await download;

        Assert.True(vm.DownloadNowCommand.CanExecute(null));
        Assert.Equal("✓ Download complete.", vm.Status.MarkedMessage);

        await FailToAddAsync(vm);
        Assert.True(vm.ToggleFavoriteCommand.CanExecute(null));
        vm.Cleanup();
    }

    // Shift+click runs the second command from the same button.
    [Fact]
    public async Task AnUpdateAlreadyRunningIsNotStartedAgainByTheOtherCommand()
    {
        var vm = await OpenWindowAsync();
        // The check itself starts on another thread
        var check = vm.CheckForUpdatesCommand.ExecuteAsync(null);
        await WaitForStartedAsync(1);
        await vm.CheckForUpdatesForceCommand.ExecuteAsync(null);
        Assert.Equal(1, _updates.Started);
        _updates.Finish();
        await check;

        var forced = vm.CheckForUpdatesForceCommand.ExecuteAsync(null);
        await WaitForStartedAsync(2);
        await vm.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.Equal(2, _updates.Started);
        _updates.Finish();
        await forced;
        vm.Cleanup();
    }

    private Task WaitForStartedAsync(int count) => TestHelpers.WaitUntilAsync(() => Task.FromResult(_updates.Started >= count));

    // The first run waits for Finish; later ones finish at once.
    private sealed class GatedDownloads : IDownloadWallpapers
    {
        private readonly TaskCompletionSource<DownloadOutcome> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

        event Action? IDownloadWallpapers.WallpapersDownloaded { add { } remove { } }

        public Task<DownloadOutcome> DownloadAllAsync() => _first.Task;

        public Task<DownloadOutcome> DownloadDueAsync() => _first.Task;

        public void Finish() => _first.TrySetResult(new DownloadOutcome(1, 0));
    }

    private sealed class GatedUpdates : ICheckForUpdates
    {
        private TaskCompletionSource _running = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Started { get; private set; }

        public Task CheckAsync(bool forceUpdate = false, IProgress<string>? progress = null)
        {
            Started++;
            return _running.Task;
        }

        public void Finish()
        {
            var running = _running;
            _running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            running.SetResult();
        }
    }
}
