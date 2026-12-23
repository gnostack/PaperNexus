using PaperNexus.Core;

namespace PaperNexus.Tests;

// The settings store of one test: the real SettingsStore in a new folder of its own, so no test can
// read, write or delete the real settings.json. A test class holds one in a field and disposes it;
// xUnit makes a new instance of the class for each test.
//
// A settings group saves half a second after a change (SettingsGroupViewModel), which is often after
// the test has ended. Such a save would make the deleted folder again and leave it behind (issue
// #294), so Dispose waits for a save under way, deletes the folder, and from then on nothing is
// written.
internal sealed class TestSettingsStore : ISettingsStore, IDisposable
{
    private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(5);

    private readonly string _folder = Directory.CreateTempSubdirectory("PaperNexus_Settings_").FullName;
    private readonly SettingsStore _store;
    private readonly object _lock = new();
    private int _savesUnderWay;
    private bool _disposed;

    // Its default download folder is a "Downloads" folder beside the settings, which no test creates
    // unless it means to.
    public TestSettingsStore()
    {
        _store = new SettingsStore(_folder, Path.Combine(_folder, "Downloads"));
    }

    public string FilePath => _store.FilePath;

    public event Action<WallpaperNexusSettings>? Saved
    {
        add => _store.Saved += value;
        remove => _store.Saved -= value;
    }

    public Task<WallpaperNexusSettings> LoadAsync() => _store.LoadAsync();

    public async Task<WallpaperNexusSettings> UpdateAsync(Action<WallpaperNexusSettings> change)
    {
        if (!TryStartSave())
            return new WallpaperNexusSettings();
        try
        {
            return await _store.UpdateAsync(change).ConfigureAwait(false);
        }
        finally
        {
            EndSave();
        }
    }

    // Puts a prepared settings file in place before the code under test runs.
    public async Task WriteAsync(WallpaperNexusSettings settings)
    {
        if (!TryStartSave())
            return;
        try
        {
            await _store.WriteAsync(settings).ConfigureAwait(false);
        }
        finally
        {
            EndSave();
        }
    }

    // False once the test is over.
    private bool TryStartSave()
    {
        lock (_lock)
        {
            if (_disposed)
                return false;
            _savesUnderWay++;
            return true;
        }
    }

    private void EndSave()
    {
        lock (_lock)
        {
            _savesUnderWay--;
            Monitor.PulseAll(_lock);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            var deadline = DateTime.UtcNow + SaveTimeout;
            while (_savesUnderWay > 0 && DateTime.UtcNow < deadline)
                Monitor.Wait(_lock, SaveTimeout);
        }

        try { Directory.Delete(_folder, true); }
        catch { }
    }
}
