using PaperNexus.Core;

namespace PaperNexus.Tests;

// The host's folders, all in the one given. PaperNexus.Tests compiles this file too, for
// TestSettingsStore.
internal sealed class TestAppFolders : IAppFolders
{
    public TestAppFolders(string folder)
    {
        SettingsFolder = folder;
        DataFolder = folder;
        DefaultDownloadFolder = Path.Combine(folder, "Downloads");
    }

    public string SettingsFolder { get; }

    public string DataFolder { get; }

    public string DefaultDownloadFolder { get; }
}
