using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

/// <summary>
/// Tests for RefreshPreviewImage file selection and the end-to-end
/// switch-then-refresh flow. Bitmap creation requires an Avalonia
/// platform backend (not available in a plain xUnit host), so these
/// tests verify file-system state rather than the Bitmap object.
/// </summary>
public class RefreshPreviewImageTests : IDisposable
{
    private readonly string _wallpaperDir;
    private readonly SettingsStore _store;
    private readonly TestDataFolder _data = new();

    public RefreshPreviewImageTests()
    {
        _wallpaperDir = Path.Combine(Path.GetTempPath(), $"PaperNexus_Test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_wallpaperDir);
        _store = TestHelpers.CreateSettingsStore();
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_wallpaperDir)) Directory.Delete(_wallpaperDir, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_store);
        _data.Dispose();
    }

    [Fact]
    public void WhenNeitherExists_SetsNull()
    {
        // Arrange
        var vm = TestHelpers.CreateViewModel(_store, _data);

        // Act
        vm.RefreshPreviewImage();

        // Assert: no file means no preview
        Assert.Null(vm.PreviewImage);
        vm.Cleanup();
    }

    [Fact]
    public void WhenPngExists_DoesNotThrow()
    {
        // Arrange
        TestHelpers.CreateSmallPng(_data.PngPath);
        var vm = TestHelpers.CreateViewModel(_store, _data);

        // Act & Assert: method should not throw
        vm.RefreshPreviewImage();
        vm.Cleanup();
    }

    [Fact]
    public void WhenJpgExists_DoesNotThrow()
    {
        // Arrange
        TestHelpers.CreateSmallJpeg(_data.JpgPath);
        var vm = TestHelpers.CreateViewModel(_store, _data);

        // Act & Assert: method should not throw
        vm.RefreshPreviewImage();
        vm.Cleanup();
    }

    [Fact]
    public async Task SwitchThenRefresh_OnlyCorrectFormatFileExists()
    {
        // Arrange: wallpaper + stale counterpart file
        var wallpaperPath = Path.Combine(_wallpaperDir, "test-wallpaper.png");
        TestHelpers.CreateSmallPng(wallpaperPath);
        File.WriteAllBytes(_data.JpgPath, [0xFF, 0xD8, 0xFF]);
        await TestHelpers.WriteSettingsAsync(_store, _wallpaperDir);

        var switcher = TestHelpers.CreateSwitcher(_store, _data);
        var vm = TestHelpers.CreateViewModel(_store, _data);

        // Act: switch wallpaper, then refresh preview (simulates window reopen)
        var result = await switcher.SwitchToNextAsync();
        vm.RefreshPreviewImage();

        // Assert: stale file cleaned up, correct file exists
        Assert.NotNull(result);
        var current = Assert.Single(_data.CurrentFiles());
        Assert.Equal(".png", Path.GetExtension(current));
        Assert.Equal(current, CurrentWallpaperFiles.Find(_data.FullPath));
        Assert.False(File.Exists(_data.JpgPath), "stale current.jpg should be deleted");
        vm.Cleanup();
    }
}
