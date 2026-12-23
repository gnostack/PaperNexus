using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// The desktop settings window's gallery, favorites and delete commands, now going through the
// shared picture library: the same messages as before, the one delete rule, and cards that
// follow changes made elsewhere in the window.
public class WallpaperConfigLibraryTests : IDisposable
{
    private readonly string _folder;
    private readonly SettingsStore _store;
    private readonly TestDataFolder _data = new();

    public WallpaperConfigLibraryTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"PaperNexus_Window_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        _store = TestHelpers.CreateSettingsStore();
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_store);
        _data.Dispose();
    }

    private string AddPicture(string name, int minutesAgo = 0)
    {
        var path = Path.Combine(_folder, name);
        TestHelpers.CreateSmallPng(path);
        File.SetLastWriteTime(path, DateTime.Now.AddMinutes(-minutesAgo));
        return path;
    }

    // The tests start a command as a button does and wait for its message.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(50);
        Assert.True(condition());
    }

    private async Task<WallpaperConfigViewModel> OpenWindowAsync(string current)
    {
        await TestHelpers.WriteSettingsAsync(_store, _folder, currentWallpaperPath: current);
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();
        vm.LoadGalleryCommand.Execute(null);
        await WaitForAsync(() => vm.Status.MarkedMessage.EndsWith("loaded."));
        return vm;
    }

    [Fact]
    public async Task LoadGallery_NewestFirst_SaysHowManyLoaded()
    {
        var a = AddPicture("A - a.png", minutesAgo: 5);
        var b = AddPicture("B - b.png", minutesAgo: 1);
        var vm = await OpenWindowAsync(a);

        Assert.Equal([b, a], vm.GalleryItems.Select(g => g.FilePath));
        Assert.Equal("✓ 2 images loaded.", vm.Status.MarkedMessage);
        vm.Cleanup();
    }

    // --- Searching (issue #251) ---

    // A shown card's buttons act on its own picture, and the Gallery's reload (its tab chosen
    // again, or Refresh) keeps the search.
    [Fact]
    public async Task Gallery_Searched_CardsActOnTheirOwnPicture_AndAReloadKeepsTheSearch()
    {
        var sea = AddPicture("Sea - a.png", minutesAgo: 1);
        var blue = AddPicture("Blue lake - b.png", minutesAgo: 5);
        var green = AddPicture("Green Lake - c.png", minutesAgo: 9);
        var vm = await OpenWindowAsync(sea);
        await TestHelpers.SearchAsync(vm.GallerySearch, "lake");
        Assert.Equal([blue, green], vm.GalleryItems.Select(g => g.FilePath));

        vm.GalleryItems[1].ToggleFavoriteCommand.Execute(null);
        vm.GalleryItems[1].ToggleBanCommand.Execute(null);
        await WaitForAsync(() => vm.GalleryItems[1].IsFavorite && vm.GalleryItems[1].IsBanned);
        vm.GalleryItems[0].DeleteCommand.Execute(null);
        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ Wallpaper deleted.");
        Assert.Equal([green], vm.GalleryItems.Select(g => g.FilePath));
        Assert.False(File.Exists(blue));

        var saved = await _store.LoadAsync();
        Assert.Equal([green], saved.FavoriteWallpapers);
        Assert.Equal([green], saved.BannedWallpapers);

        var hill = AddPicture("Hill - d.png");
        var frozen = AddPicture("Frozen lake - e.png", minutesAgo: 2);
        vm.LoadGalleryCommand.Execute(null);
        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ 4 images loaded.");
        Assert.Equal([frozen, green], vm.GalleryItems.Select(g => g.FilePath));

        vm.GallerySearch.ClearSearch();
        Assert.Equal([hill, sea, frozen, green], vm.GalleryItems.Select(g => g.FilePath));
        vm.Cleanup();
    }

    // Deleting the last match: the window says nothing matches, and the hidden pictures stay.
    [Fact]
    public async Task Gallery_Searched_DeletingTheLastMatch_LeavesNoMatches()
    {
        var sea = AddPicture("Sea - a.png", minutesAgo: 1);
        AddPicture("Lake - b.png", minutesAgo: 5);
        var vm = await OpenWindowAsync(sea);
        await TestHelpers.SearchAsync(vm.GallerySearch, "lake");

        vm.GalleryItems.Single().DeleteCommand.Execute(null);
        await WaitForAsync(() => vm.GallerySearch.HasNoMatches);

        Assert.Equal("No wallpapers match \"lake\".", vm.GallerySearch.NoMatchesText);
        vm.GallerySearch.ClearSearch();
        Assert.Equal([sea], vm.GalleryItems.Select(g => g.FilePath));
        vm.Cleanup();
    }

    // Hearts and deletes made outside the Favorites tab reach the cards its search hides: a
    // hidden favorite is never added twice, and a removed one is gone when the search ends.
    [Fact]
    public async Task Favorites_Searched_FollowChangesToHiddenCards()
    {
        var sea = AddPicture("Sea - a.png", minutesAgo: 1);
        var lake = AddPicture("Lake - b.png", minutesAgo: 5);
        var hill = AddPicture("Hill - c.png", minutesAgo: 9);
        await TestHelpers.WriteSettingsAsync(_store, _folder, currentWallpaperPath: sea);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers = [lake, hill]);
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();
        await TestHelpers.SearchAsync(vm.FavoritesSearch, "lake");
        Assert.Equal([lake], vm.FavoriteWallpapers.Select(f => f.FilePath));

        vm.ToggleFavoriteCommand.Execute(null);
        await WaitForAsync(() => vm.FavoritesSearch.All.Count == 3);
        Assert.Equal([lake], vm.FavoriteWallpapers.Select(f => f.FilePath));
        vm.LoadGalleryCommand.Execute(null);
        await WaitForAsync(() => vm.GalleryItems.Count == 3);
        vm.GalleryItems.Single(g => g.FilePath == hill).ToggleFavoriteCommand.Execute(null);
        await WaitForAsync(() => vm.FavoritesSearch.All.Count == 2);

        vm.FavoritesSearch.ClearSearch();
        Assert.Equal([lake, sea], vm.FavoriteWallpapers.Select(f => f.FilePath));
        vm.Cleanup();
    }

    [Fact]
    public async Task LoadGallery_FolderMissing_SaysSo()
    {
        await TestHelpers.WriteSettingsAsync(_store, Path.Combine(_folder, "missing"));
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();

        vm.LoadGalleryCommand.Execute(null);

        await WaitForAsync(() => vm.Status.MarkedMessage == "✗ Wallpapers folder not configured or not found.");
        vm.Cleanup();
    }

    // The gallery heart shows no message, as before; the card and the Favorites tab follow.
    [Fact]
    public async Task GalleryHeart_AddsTheFavoriteCard_WithoutAMessage()
    {
        var a = AddPicture("A - a.png");
        var b = AddPicture("B - b.png");
        var vm = await OpenWindowAsync(a);
        await WaitForAsync(() => vm.Status.MarkedMessage == string.Empty);
        var card = vm.GalleryItems.Single(g => g.FilePath == b);

        await card.ToggleFavoriteCommand.ExecuteAsync(null);

        Assert.True(card.IsFavorite);
        Assert.Equal([b], vm.FavoriteWallpapers.Select(f => f.FilePath));
        Assert.Equal(string.Empty, vm.Status.MarkedMessage);
        Assert.Equal([b], (await _store.LoadAsync()).FavoriteWallpapers);
        vm.Cleanup();
    }

    // Removing a favorite on its Favorites card now also clears the gallery card's heart.
    [Fact]
    public async Task RemovingAFavoriteCard_ClearsTheGalleryHeart()
    {
        var a = AddPicture("A - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _folder, currentWallpaperPath: a);
        await _store.UpdateAsync(latest => latest.FavoriteWallpapers.Add(a));
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();
        vm.LoadGalleryCommand.Execute(null);
        await WaitForAsync(() => vm.GalleryItems.Count == 1);
        Assert.True(vm.GalleryItems[0].IsFavorite);
        Assert.True(vm.IsCurrentWallpaperFavorited);

        vm.FavoriteWallpapers[0].ToggleFavoriteCommand.Execute(null);

        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ Removed from favorites.");
        Assert.False(vm.GalleryItems[0].IsFavorite);
        Assert.False(vm.IsCurrentWallpaperFavorited);
        Assert.Empty(vm.FavoriteWallpapers);
        vm.Cleanup();
    }

    [Fact]
    public async Task GalleryBan_FlagsTheCard_WithoutAMessage()
    {
        var a = AddPicture("A - a.png");
        var b = AddPicture("B - b.png");
        var vm = await OpenWindowAsync(a);
        await WaitForAsync(() => vm.Status.MarkedMessage == string.Empty);
        var card = vm.GalleryItems.Single(g => g.FilePath == b);

        await card.ToggleBanCommand.ExecuteAsync(null);

        Assert.True(card.IsBanned);
        Assert.Equal(string.Empty, vm.Status.MarkedMessage);
        Assert.Equal([b], (await _store.LoadAsync()).BannedWallpapers);
        vm.Cleanup();
    }

    [Fact]
    public async Task GalleryDelete_TheCurrent_SwitchesAndSaysWhich()
    {
        var a = AddPicture("A - a.png");
        var b = AddPicture("B - b.png");
        var vm = await OpenWindowAsync(b);

        vm.GalleryItems.Single(g => g.FilePath == b).DeleteCommand.Execute(null);

        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ Deleted and switched to: A");
        Assert.Equal(a, vm.CurrentWallpaperPath);
        Assert.Equal([a], vm.GalleryItems.Select(g => g.FilePath));
        vm.Cleanup();
    }

    // The window's own delete removes the picture from favorites and bans too (one delete rule
    // everywhere) and from the gallery, then switches to the next.
    [Fact]
    public async Task DeleteCurrentWallpaper_RemovesFavoriteAndBan_ThenSwitches()
    {
        var a = AddPicture("A - a.png");
        var b = AddPicture("B - b.png");
        await TestHelpers.WriteSettingsAsync(_store, _folder, currentWallpaperPath: b);
        await _store.UpdateAsync(latest =>
        {
            latest.FavoriteWallpapers.Add(b);
            latest.BannedWallpapers.Add(b);
        });
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();
        vm.LoadGalleryCommand.Execute(null);
        await WaitForAsync(() => vm.GalleryItems.Count == 2);

        vm.DeleteCurrentWallpaperCommand.Execute(null);

        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ Deleted and switched to: A");
        var saved = await _store.LoadAsync();
        Assert.False(File.Exists(b));
        Assert.Empty(saved.FavoriteWallpapers);
        Assert.Empty(saved.BannedWallpapers);
        Assert.Empty(vm.FavoriteWallpapers);
        Assert.Equal([a], vm.GalleryItems.Select(g => g.FilePath));
        vm.Cleanup();
    }

    [Fact]
    public async Task DeleteCurrentWallpaper_TheLast_SaysNoMoreInFolder()
    {
        var only = AddPicture("Only - a.png");
        await TestHelpers.WriteSettingsAsync(_store, _folder, currentWallpaperPath: only);
        var vm = TestHelpers.CreateViewModel(_store, _data);
        await vm.LoadAsync();

        vm.DeleteCurrentWallpaperCommand.Execute(null);

        await WaitForAsync(() => vm.Status.MarkedMessage == "✓ Wallpaper deleted. No more wallpapers in folder.");
        Assert.Equal("(none)", vm.CurrentWallpaperName);
        vm.Cleanup();
    }
}
