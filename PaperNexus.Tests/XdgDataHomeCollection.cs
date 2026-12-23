using Xunit;

namespace PaperNexus.Tests;

// Guards XDG_DATA_HOME, an environment variable and so one value for the whole test process.
// DesktopEntryTests points it at a temporary folder, because DesktopEntry reads it there, and it also
// moves PlatformPaths.DefaultInstallDirectory (DesktopAppFolders.SettingsFolder), which reads it through
// .NET. xUnit runs the classes of one collection one after another, so every test class that sets it or
// reads one of those belongs here (issue #294).
[CollectionDefinition(Name)]
public sealed class XdgDataHomeCollection
{
    public const string Name = "XDG_DATA_HOME";
}
