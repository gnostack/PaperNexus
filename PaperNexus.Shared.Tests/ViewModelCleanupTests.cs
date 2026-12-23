using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// Tests for WallpaperConfigViewModel lifecycle: construction, Cleanup, and related edge cases.
public class ViewModelCleanupTests : IAsyncLifetime, IDisposable
{
    private readonly string _wallpaperDir;
    private readonly SettingsStore _store;
    private readonly TestDataFolder _data = new();

    public ViewModelCleanupTests()
    {
        _wallpaperDir = Path.Combine(Path.GetTempPath(), $"PaperNexus_VM_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_wallpaperDir);
        _store = TestHelpers.CreateSettingsStore();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        // Allow any fire-and-forget saves triggered during the test to complete before
        // Dispose deletes the test's folders, so they do not hold a file lock on its settings file.
        await Task.Delay(1000);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_wallpaperDir)) Directory.Delete(_wallpaperDir, true); }
        catch { }
        TestHelpers.DeleteSettingsStore(_store);
        _data.Dispose();
    }

    // The app's exit waits for this and then ends the process (issue #236): a change still
    // waiting for its half second is on disk once it completes.
    [Fact]
    public async Task SavePendingAsync_WritesAWaitingChangeBeforeCompleting()
    {
        var vm = TestHelpers.CreateViewModel(_store, _data);
        vm.Download.RetentionDays = 31;

        await vm.SavePendingAsync();

        Assert.Equal(31, (await _store.LoadAsync()).Download.RetentionDays);
    }

    // Regression guard: calling Cleanup() while a debounced save is still pending must not throw
    // ObjectDisposedException from the status line, which the save reports to after the cleanup.
    [Fact]
    public async Task Cleanup_WithPendingSave_DoesNotThrow()
    {
        var vm = TestHelpers.CreateViewModel(_store, _data);

        // Trigger a property change to arm the debounce timer (sets _hasPendingSave = true
        // while _isLoading is false, as would happen during normal use).
        vm.Download.RetentionDays = 30;

        // Act: Cleanup() is called synchronously before the debounce delay elapses.
        // The pending save is fire-and-forget; it must not produce an unobserved exception.
        var ex = Record.Exception(() => vm.Cleanup());

        Assert.Null(ex);

        // Wait for the in-flight SaveSettingsAsync to finish so it releases settings.json
        // before Dispose deletes the test's folders.
        await Task.Delay(1000);
    }

    // A group's save still in flight when the window closes reports to the line afterwards; that
    // must not throw.
    [Fact]
    public async Task ALineShownAfterCleanup_DoesNotThrow()
    {
        var vm = TestHelpers.CreateViewModel(_store, _data);
        vm.Download.RetentionDays = 30;
        vm.Cleanup();

        var ex = Record.Exception(() => vm.Status.Show("test", StatusTone.Success, ActionStart.Now(), durationMs: 1));

        Assert.Null(ex);
        // Wait for the in-flight save to finish so it releases settings.json before Dispose
        await Task.Delay(1000);
    }
}
