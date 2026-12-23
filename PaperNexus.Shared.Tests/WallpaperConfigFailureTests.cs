using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// What the desktop window's status bar says when an action fails (issue #276), and that the
// exception's own words go to the log instead. Everything fails with a message the screen must
// never show.
public sealed class WallpaperConfigFailureTests : IDisposable
{
    private const string Detail = "UnauthorizedAccess_IODenied_Path, /home/someone/.settings.tmp";
    private const string CheckSpace = " Check your free space and try again.";

    private readonly SettingsStore _realStore = TestHelpers.CreateSettingsStore();
    private readonly TestDataFolder _data = new();
    private readonly FailingStore _store;
    private readonly RecordingLogger<WallpaperConfigViewModel> _logger = new();
    private readonly Broken _broken = new();

    public WallpaperConfigFailureTests()
    {
        _store = new FailingStore(_realStore);
    }

    public void Dispose()
    {
        TestHelpers.DeleteSettingsStore(_realStore);
        _data.Dispose();
    }

    private async Task<WallpaperConfigViewModel> CreateAsync()
    {
        var current = Path.Combine(Path.GetDirectoryName(_realStore.FilePath)!, "One - a.png");
        TestHelpers.CreateSmallPng(current);
        await _realStore.WriteAsync(new WallpaperNexusSettings
        {
            CurrentWallpaperPath = current,
            Sources = [new WallpaperSource { Name = "Lakes", Url = "https://feeds.test/f", IsEnabled = true }],
        });
        var viewModel = TestHelpers.CreateViewModel(
            _store, _data, downloader: _broken, pictures: _broken, switcher: _broken, updates: _broken, opener: _broken, logger: _logger);
        await viewModel.LoadAsync();
        _store.UpdatesBeforeFailing = 0;
        return viewModel;
    }

    // Runs an action, waits for its red line, and checks the line and the log.
    private async Task AssertFailsAsync(WallpaperConfigViewModel viewModel, Func<object?> start, string expected)
    {
        _logger.Entries.Clear();
        viewModel.Status.Clear();

        start();

        await TestHelpers.WaitUntilAsync(() => Task.FromResult(viewModel.Status.MarkedMessage.StartsWith('✗')));
        Assert.Equal("✗ " + expected, viewModel.Status.MarkedMessage);
        Assert.Contains(Detail, Assert.Single(_logger.Entries));
    }

    [Fact]
    public async Task TheFooterAndCurrentWallpaperButtons()
    {
        var vm = await CreateAsync();

        await AssertFailsAsync(vm, () => vm.DownloadNowCommand.ExecuteAsync(null), "Could not finish the download." + CheckSpace);
        await AssertFailsAsync(vm, () => vm.NextWallpaperCommand.ExecuteAsync(null), "Could not change the wallpaper. Try again.");
        await AssertFailsAsync(vm, () => vm.RandomWallpaperCommand.ExecuteAsync(null), "Could not change the wallpaper. Try again.");
        await AssertFailsAsync(vm, () => vm.DeleteCurrentWallpaperCommand.ExecuteAsync(null), "Could not delete the wallpaper. Try again.");
        await AssertFailsAsync(vm, () => vm.ToggleFavoriteCommand.ExecuteAsync(null), "Could not add the wallpaper to your favorites." + CheckSpace);
        await AssertFailsAsync(vm, () => { vm.OpenCurrentWallpaperCommand.Execute(null); return null; }, "Could not open the wallpaper. Check that you have an app for pictures.");
        await AssertFailsAsync(vm, () => vm.CheckForUpdatesCommand.ExecuteAsync(null), "Could not update PaperNexus. Check your connection and try again.");
        await AssertFailsAsync(vm, () => vm.CheckForUpdatesForceCommand.ExecuteAsync(null), "Could not update PaperNexus. Check your connection and try again.");
        vm.Cleanup();
    }

    [Fact]
    public async Task TheGalleryAndItsCards()
    {
        var vm = await CreateAsync();
        await vm.LoadGalleryCommand.ExecuteAsync(null);
        var card = Assert.Single(vm.GallerySearch.All);

        await AssertFailsAsync(vm, () => card.SetAsCurrentCommand.ExecuteAsync(null), "Could not change the wallpaper. Try again.");
        await AssertFailsAsync(vm, () => card.ToggleFavoriteCommand.ExecuteAsync(null), "Could not add the wallpaper to your favorites." + CheckSpace);
        await AssertFailsAsync(vm, () => card.ToggleBanCommand.ExecuteAsync(null), "Could not ban the wallpaper." + CheckSpace);
        await AssertFailsAsync(vm, () => card.DeleteCommand.ExecuteAsync(null), "Could not delete the wallpaper. Try again.");
        _broken.ListingFails = true;
        await AssertFailsAsync(vm, () => vm.LoadGalleryCommand.ExecuteAsync(null), "Could not list your wallpapers. Check your wallpapers folder setting.");
        vm.Cleanup();
    }

    [Fact]
    public async Task AFavoritesCardAndASourcesRow()
    {
        var vm = await CreateAsync();
        var favorite = Assert.Single(vm.FavoriteWallpapers);
        var source = Assert.Single(vm.Sources);

        await AssertFailsAsync(vm, () => favorite.ToggleFavoriteCommand.ExecuteAsync(null), "Could not remove the wallpaper from your favorites." + CheckSpace);
        await AssertFailsAsync(vm, () => source.IsEnabled = false, "Could not turn the source off." + CheckSpace);
        Assert.True(source.IsEnabled);
        await AssertFailsAsync(vm, () => source.DeleteCommand.ExecuteAsync(null), "Could not delete the source." + CheckSpace);
        Assert.Single(vm.Sources);
        vm.Cleanup();
    }

    // Host services whose every action fails, and one listed picture.
    private sealed class Broken : IWallpaperLibrary, ISwitchWallpaper, IDownloadWallpapers, ICheckForUpdates, IShellOpener
    {
        private static readonly LibraryPicture Picture = new("/pictures/One - a.png", "One", false, false);

        public bool ListingFails { get; set; }

        public bool IsSwitching => false;

        event Action<LibraryChange>? IWallpaperLibrary.Changed { add { } remove { } }

        event Action<string>? ISwitchWallpaper.WallpaperChanged { add { } remove { } }

        event Action? IDownloadWallpapers.WallpapersDownloaded { add { } remove { } }

        public Task<GalleryListing> ListGalleryAsync() => ListingFails ? throw Error() : Task.FromResult(new GalleryListing(true, [Picture]));

        // A favorite that is not the current wallpaper, so the current one's heart is off
        public Task<IReadOnlyList<LibraryPicture>> ListFavoritesAsync() =>
            Task.FromResult<IReadOnlyList<LibraryPicture>>([Picture with { Path = "/pictures/Two - b.png", IsFavorite = true }]);

        public Task<LibraryPicture> GetPictureAsync(string path) => Task.FromResult(Picture);

        public Task<int> SetFavoriteAsync(string path, bool isFavorite) => throw Error();

        public Task SetBannedAsync(string path, bool isBanned) => throw Error();

        public Task<DeleteOutcome> DeleteAsync(string path) => throw Error();

        public Task<string?> SwitchToNextAsync() => throw Error();

        public Task<string?> SwitchToRandomAsync() => throw Error();

        public Task<string?> SwitchToSpecificAsync(string path) => throw Error();

        public Task<bool> HasWallpapersAsync() => Task.FromResult(true);

        public Task<DownloadOutcome> DownloadAllAsync() => throw Error();

        public Task<DownloadOutcome> DownloadDueAsync() => throw Error();

        public Task CheckAsync(bool forceUpdate = false, IProgress<string>? progress = null) => throw Error();

        public void Open(string target) => throw Error();

        public void OpenFolder(string folderPath) => throw Error();

        private static UnauthorizedAccessException Error() => new(Detail);
    }
}
