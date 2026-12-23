using PaperNexus.Core;

namespace PaperNexus.Tests;

// Saves as the real store does until its count runs out; then every save fails.
internal sealed class FailingStore(ISettingsStore inner) : ISettingsStore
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
            throw new UnauthorizedAccessException("UnauthorizedAccess_IODenied_Path, /home/someone/.settings.tmp");
        if (UpdatesBeforeFailing is not null)
            UpdatesBeforeFailing--;
        return inner.UpdateAsync(change);
    }
}
