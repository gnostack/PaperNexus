using PaperNexus.Core;

namespace PaperNexus.Tests;

// The part that needs SettingsStore's internal WriteAsync, which only this test project can call.
internal sealed partial class TestSettingsStore
{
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
}
