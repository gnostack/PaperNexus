using Microsoft.Extensions.Logging.Abstractions;
using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// What each failure of a wallpaper action says (issue #276), with the real library and switcher
// over a settings store and a device that can be made to fail at each step. A change or a delete
// that got half way says which half happened.
public sealed class WallpaperFailureTests : IDisposable
{
    private const string ChangedNotSaved = "Wallpaper changed, but your settings could not be saved. Check your free space and try again.";
    private const string DeletedNotSaved = "Wallpaper deleted, but your settings could not be saved. Check your free space and try again.";
    private const string DeletedNextNotSet = "Wallpaper deleted, but the next one could not be set. Use Next to try again.";

    private readonly string _folder = Directory.CreateTempSubdirectory("PaperNexus_Failures_").FullName;
    private readonly SettingsStore _realStore = TestHelpers.CreateSettingsStore();
    private readonly FailingStore _store;
    private readonly Applier _applier = new();
    private readonly SwitchWallpaper _switcher;
    private readonly WallpaperLibrary _library;

    public WallpaperFailureTests()
    {
        _store = new FailingStore(_realStore);
        _switcher = new SwitchWallpaper(NullLogger<SwitchWallpaper>.Instance, _applier, _store, TestHelpers.AppFolders, TestSettingRules.Desktop);
        _library = new WallpaperLibrary(_store, _switcher);
    }

    public void Dispose()
    {
        TestHelpers.Cleanup();
        try { Directory.Delete(_folder, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_realStore);
    }

    // Two pictures, A current.
    private async Task<(string A, string B)> TwoPicturesAsync()
    {
        var a = Path.Combine(_folder, "A - a.png");
        var b = Path.Combine(_folder, "B - b.png");
        TestHelpers.CreateSmallPng(a);
        TestHelpers.CreateSmallPng(b);
        await TestHelpers.WriteSettingsAsync(_realStore, _folder, currentWallpaperPath: a);
        return (a, b);
    }

    private GalleryViewModel CreateGallery(IWallpaperLibrary? library = null) => TestHelpers.WithoutSynchronizationContext(
        () => new GalleryViewModel(library ?? _library, _switcher, _applier, new EasterEggRequests(), NullLogger<GalleryViewModel>.Instance));

    private CurrentWallpaperViewModel CreateCurrent() => TestHelpers.WithoutSynchronizationContext(
        () => new CurrentWallpaperViewModel(_store, _library, _switcher, new NoDownloads(), _applier, new EasterEggRequests(), NullLogger<CurrentWallpaperViewModel>.Instance));

    // --- Changing the wallpaper ---

    [Fact]
    public async Task Change_TheDeviceRefuses_SaysItDidNotChange()
    {
        var (_, b) = await TwoPicturesAsync();
        using var gallery = CreateGallery();
        await gallery.LoadAsync();
        _applier.Refuses = true;

        await gallery.Items.Single(i => i.FilePath == b).SetAsCurrentCommand.ExecuteAsync(null);

        Assert.Equal("Could not change the wallpaper. Try again.", gallery.Status.Message);
        Assert.True(gallery.Status.IsError);
    }

    [Fact]
    public async Task Change_TheDeviceChangedButTheSaveFailed_SaysBoth()
    {
        var (_, b) = await TwoPicturesAsync();
        using var gallery = CreateGallery();
        using var current = CreateCurrent();
        await gallery.LoadAsync();
        await current.LoadAsync();
        _store.UpdatesBeforeFailing = 0;

        await gallery.Items.Single(i => i.FilePath == b).SetAsCurrentCommand.ExecuteAsync(null);
        await current.NextCommand.ExecuteAsync(null);

        Assert.Equal(2, _applier.Sets);
        Assert.Equal(ChangedNotSaved, gallery.Status.Message);
        Assert.Equal(ChangedNotSaved, current.ErrorMessage);
        Assert.True(current.CanSwitch);
    }

    // --- Deleting ---

    [Fact]
    public async Task Delete_TheFileStays_SaysItWasNotDeleted()
    {
        await TwoPicturesAsync();
        using var gallery = CreateGallery(new UndeletableLibrary(_library));
        await gallery.LoadAsync();

        await gallery.Items[0].DeleteCommand.ExecuteAsync(null);

        Assert.Equal("Could not delete the wallpaper. Try again.", gallery.Status.Message);
        Assert.Equal(2, gallery.Items.Count);
    }

    // The card stays, and deleting it again finishes the delete.
    [Fact]
    public async Task Delete_TheFileGoesButTheSaveFails_SaysBoth_AndASecondDeleteFinishes()
    {
        var (_, b) = await TwoPicturesAsync();
        using var gallery = CreateGallery();
        await gallery.LoadAsync();
        var card = gallery.Items.Single(i => i.FilePath == b);
        _store.UpdatesBeforeFailing = 0;

        await card.DeleteCommand.ExecuteAsync(null);

        Assert.False(File.Exists(b));
        Assert.Equal(DeletedNotSaved, gallery.Status.Message);
        Assert.Contains(card, gallery.Items);

        _store.UpdatesBeforeFailing = null;
        await card.DeleteCommand.ExecuteAsync(null);

        Assert.Equal("Wallpaper deleted.", gallery.Status.Message);
        Assert.DoesNotContain(card, gallery.Items);
    }

    [Fact]
    public async Task Delete_TheNextIsRefused_SaysTheWallpaperIsDeleted_AndNextStillWorks()
    {
        var (a, b) = await TwoPicturesAsync();
        using var current = CreateCurrent();
        await current.LoadAsync();
        _applier.Refuses = true;

        await current.DeleteCommand.ExecuteAsync(null);

        Assert.False(File.Exists(a));
        Assert.Equal(DeletedNextNotSet, current.Status.Message);
        Assert.True(current.Status.IsError);
        Assert.True(current.CanSwitch);

        _applier.Refuses = false;
        await current.NextCommand.ExecuteAsync(null);
        Assert.Equal(b, current.PicturePath);
    }

    // The delete is saved and the device shows the next wallpaper; only recording it failed.
    [Fact]
    public async Task Delete_TheNextIsSetButNotSaved_SaysTheSettingsWereNotSaved()
    {
        var (a, _) = await TwoPicturesAsync();
        using var gallery = CreateGallery();
        await gallery.LoadAsync();
        _store.UpdatesBeforeFailing = 1;

        await gallery.Items.Single(i => i.FilePath == a).DeleteCommand.ExecuteAsync(null);

        Assert.Equal(1, _applier.Sets);
        Assert.Equal(DeletedNotSaved, gallery.Status.Message);
        Assert.DoesNotContain(gallery.Items, i => i.FilePath == a);
    }

    // --- Hearts and bans ---

    [Theory]
    [InlineData(false, "Could not add the wallpaper to your favorites. Check your free space and try again.", "Could not ban the wallpaper. Check your free space and try again.")]
    [InlineData(true, "Could not remove the wallpaper from your favorites. Check your free space and try again.", "Could not put the wallpaper back in rotation. Check your free space and try again.")]
    public async Task HeartAndBan_TheSaveFails_SaysWhichWay(bool marked, string heart, string ban)
    {
        var (a, _) = await TwoPicturesAsync();
        if (marked)
            await _realStore.UpdateAsync(latest => { latest.FavoriteWallpapers.Add(a); latest.BannedWallpapers.Add(a); });
        using var gallery = CreateGallery();
        using var current = CreateCurrent();
        await gallery.LoadAsync();
        await current.LoadAsync();
        var card = gallery.Items.Single(i => i.FilePath == a);
        _store.UpdatesBeforeFailing = 0;

        await card.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.Equal(heart, gallery.Status.Message);
        await card.ToggleBanCommand.ExecuteAsync(null);
        Assert.Equal(ban, gallery.Status.Message);
        await current.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.Equal(heart, current.Status.Message);

        Assert.Equal(marked, card.IsFavorite);
        Assert.Equal(marked, card.IsBanned);
        Assert.Equal(marked, current.IsFavorite);
    }

    [Fact]
    public async Task Favorites_RemoveFails_KeepsTheCardAndSaysSo()
    {
        var (a, _) = await TwoPicturesAsync();
        await _realStore.UpdateAsync(latest => latest.FavoriteWallpapers.Add(a));
        using var favorites = TestHelpers.WithoutSynchronizationContext(
            () => new FavoritesViewModel(_library, _switcher, _applier, NullLogger<FavoritesViewModel>.Instance));
        await favorites.LoadAsync();
        _store.UpdatesBeforeFailing = 0;

        await favorites.Items[0].ToggleFavoriteCommand.ExecuteAsync(null);

        Assert.Equal("Could not remove the wallpaper from your favorites. Check your free space and try again.", favorites.Status.Message);
        Assert.Single(favorites.Items);
    }

    [Fact]
    public async Task Gallery_TheFolderCannotBeRead_SaysSo()
    {
        using var gallery = CreateGallery(new UndeletableLibrary(_library) { ListingFails = true });

        await gallery.LoadAsync();

        Assert.Equal("Could not list your wallpapers. Close PaperNexus and open it again.", gallery.Status.Message);
    }

    // Saves as the real store does until its count runs out; then every save fails.
    private sealed class FailingStore(ISettingsStore inner) : ISettingsStore
    {
        // How many more saves work, or null for all of them.
        public int? UpdatesBeforeFailing { get; set; }

        public event Action<WallpaperNexusSettings>? Saved
        {
            add => inner.Saved += value;
            remove => inner.Saved -= value;
        }

        public Task<WallpaperNexusSettings> LoadAsync() => inner.LoadAsync();

        public Task<WallpaperNexusSettings> UpdateAsync(Action<WallpaperNexusSettings> change)
        {
            if (UpdatesBeforeFailing == 0)
                throw new UnauthorizedAccessException("UnauthorizedAccess_IODenied_Path, /data/files/.settings.tmp");
            if (UpdatesBeforeFailing is not null)
                UpdatesBeforeFailing--;
            return inner.UpdateAsync(change);
        }
    }

    private sealed class Applier : IWallpaperApplier
    {
        public bool Refuses { get; set; }

        public int Sets { get; private set; }

        public bool CanSetWallpaper => true;

        public WallpaperCanvas? GetCanvas() => null;

        public bool SetWallpaper(string wallpaperPath)
        {
            if (Refuses)
                return false;
            Sets++;
            return true;
        }

        public void ApplyFillStyle(WallpaperFillStyle style) { }
    }

    // The real library, except that a picture's file cannot be deleted.
    private sealed class UndeletableLibrary(IWallpaperLibrary inner) : IWallpaperLibrary
    {
        public bool ListingFails { get; set; }

        public event Action<LibraryChange>? Changed
        {
            add => inner.Changed += value;
            remove => inner.Changed -= value;
        }

        public Task<GalleryListing> ListGalleryAsync() =>
            ListingFails ? throw new UnauthorizedAccessException("UnauthorizedAccess_IODenied_Path") : inner.ListGalleryAsync();

        public Task<IReadOnlyList<LibraryPicture>> ListFavoritesAsync() => inner.ListFavoritesAsync();

        public Task<LibraryPicture> GetPictureAsync(string path) => inner.GetPictureAsync(path);

        public Task<int> SetFavoriteAsync(string path, bool isFavorite) => inner.SetFavoriteAsync(path, isFavorite);

        public Task SetBannedAsync(string path, bool isBanned) => inner.SetBannedAsync(path, isBanned);

        public Task<DeleteOutcome> DeleteAsync(string path) => throw new IOException("The file is in use.");
    }

    private sealed class NoDownloads : IDownloadWallpapers
    {
        public event Action? WallpapersDownloaded { add { } remove { } }

        public Task<DownloadOutcome> DownloadAllAsync() => Task.FromResult(new DownloadOutcome(0, 0));

        public Task<DownloadOutcome> DownloadDueAsync() => Task.FromResult(new DownloadOutcome(0, 0));
    }
}
