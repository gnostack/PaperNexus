using Microsoft.Extensions.Logging.Abstractions;
using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// The desktop's own settings group: the folder, run on startup, minimize to tray and automatic
// updates. Like every group it writes only its own settings, and the sign-in registration
// follows the box.
public class DesktopSettingsViewModelTests : IDisposable
{
    private readonly string _directory;
    private readonly SettingsStore _store;

    public DesktopSettingsViewModelTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"PaperNexus_DesktopGroup_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _store = new SettingsStore(new GroupFolders(_directory));
    }

    public void Dispose()
    {
        try { Directory.Delete(_directory, true); } catch { }
    }

    [Fact]
    public async Task WritesOnlyTheDesktopsOwnSettings()
    {
        await _store.UpdateAsync(latest =>
        {
            latest.Download.RetentionDays = 12;
            latest.Slideshow.Order = SlideshowOrder.Random;
            latest.Annotation.FontSize = 33;
            latest.DebugMode = true;
            latest.FavoriteWallpapers.Add("/kept/favorite.png");
        });
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance);
        await group.LoadAsync();

        group.Folder = "/new/folder";
        group.RunOnStartup = false;
        group.MinimizeToTray = false;
        group.AutoUpdatesEnabled = false;
        await group.SaveNowAsync();

        var saved = await _store.LoadAsync();
        Assert.Equal("/new/folder", saved.Download.Folder);
        Assert.False(saved.RunOnStartup);
        Assert.False(saved.MinimizeToTray);
        Assert.False(saved.AutoUpdatesEnabled);
        Assert.Equal(12, saved.Download.RetentionDays);
        Assert.Equal(SlideshowOrder.Random, saved.Slideshow.Order);
        Assert.Equal(33, saved.Annotation.FontSize);
        Assert.True(saved.DebugMode);
        Assert.Equal(["/kept/favorite.png"], saved.FavoriteWallpapers);
    }

    [Fact]
    public async Task RunOnStartup_UpdatesTheSignInRegistrationAtOnce()
    {
        var registration = new RecordingStartupRegistration();
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();

        group.RunOnStartup = false;
        group.RunOnStartup = true;

        Assert.Equal([false, true], registration.Updates);
    }

    [Theory]
    [InlineData(false, "Could not stop PaperNexus from starting when you sign in. Try again.")]
    [InlineData(true, "Could not set PaperNexus to start when you sign in. Try again.")]
    public async Task RunOnStartup_AFailedRegistrationIsReported(bool turningOn, string expected)
    {
        await _store.UpdateAsync(latest => latest.RunOnStartup = !turningOn);
        var registration = new RecordingStartupRegistration { Failure = new IOException("read-only") };
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();
        var reports = new List<SettingsStatus>();
        group.StatusReported += reports.Add;

        group.RunOnStartup = turningOn;

        var report = Assert.Single(reports);
        Assert.Equal(expected, report.Text);
        Assert.Equal(StatusTone.Error, report.Tone);
    }

    // The setting is saved half a second after the box changes, which used to put "Settings
    // saved." over the failure (issue #278).
    [Fact]
    public async Task RunOnStartup_ItsOwnSaveLeavesTheFailureOnTheLine_AndALaterChangeTakesItAway()
    {
        await _store.UpdateAsync(latest => latest.RunOnStartup = true);
        var registration = new RecordingStartupRegistration { Failure = new IOException("read-only") };
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();
        using var line = new StatusLine();
        var reports = new List<SettingsStatus>();
        group.StatusReported += line.Show;
        group.StatusReported += reports.Add;

        group.RunOnStartup = false;
        await WaitForAsync(() => reports.Count == 2);

        Assert.Equal(SettingsGroupViewModel.SavedText, reports[1].Text);
        Assert.False((await _store.LoadAsync()).RunOnStartup);
        Assert.Equal("Could not stop PaperNexus from starting when you sign in. Try again.", line.Message);

        group.MinimizeToTray = false;
        await WaitForAsync(() => reports.Count == 3);

        Assert.Equal(SettingsGroupViewModel.SavedText, line.Message);
    }

    [Fact]
    public void OpenFolder_ThatWorksTakesAnEarlierFailureAway()
    {
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance)
        {
            Folder = "/pictures",
        };
        using var line = new StatusLine();
        group.StatusReported += line.Show;
        line.ShowFailure(FailureSentences.FolderNotOpened);

        group.OpenFolderCommand.Execute(null);

        Assert.False(line.IsShown);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(50);
        Assert.True(condition());
    }

    [Fact]
    public void OpenFolder_AFailureIsReported()
    {
        var group = new DesktopSettingsViewModel(_store, new FailingShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance)
        {
            Folder = "/gone",
        };
        var reports = new List<SettingsStatus>();
        group.StatusReported += reports.Add;

        group.OpenFolderCommand.Execute(null);

        Assert.Equal("Could not open the folder. Check that it still exists.", Assert.Single(reports).Text);
    }

    [Fact]
    public async Task RunOnStartup_TheInstalledCopyCanChangeIt()
    {
        var registration = new RecordingStartupRegistration();
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();

        Assert.True(group.CanChangeRunOnStartup);
        Assert.Equal(DesktopSettingsViewModel.RunOnStartupDescription, group.RunOnStartupHint);
    }

    [Fact]
    public async Task RunOnStartup_ACopyThatIsNotInstalledShowsWhyItCannotChangeIt()
    {
        var registration = new RecordingStartupRegistration
        {
            CanUpdate = false,
            ExecutableFolder = "/home/someone/build/net10.0",
        };
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();

        Assert.False(group.CanChangeRunOnStartup);
        Assert.Equal(
            "Only the installed copy of PaperNexus can change this. This copy runs from /home/someone/build/net10.0.",
            group.RunOnStartupHint);
    }

    [Fact]
    public async Task RunOnStartup_ACopyThatIsNotInstalledNeverRegistersOrSavesIt()
    {
        // The installed copy saved false; a build-folder copy shares the same settings.json.
        await _store.UpdateAsync(latest => latest.RunOnStartup = false);
        var registration = new RecordingStartupRegistration { CanUpdate = false };
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);
        await group.LoadAsync();

        // Loading the saved false does not apply it, and neither does a change to the box.
        Assert.False(group.RunOnStartup);
        group.RunOnStartup = true;
        // Another of the group's settings is saved; Run on startup stays out of that save.
        group.MinimizeToTray = false;
        await group.SaveNowAsync();

        Assert.Empty(registration.Updates);
        var saved = await _store.LoadAsync();
        Assert.False(saved.RunOnStartup);
        Assert.False(saved.MinimizeToTray);
    }

    [Fact]
    public async Task RunOnStartup_TheInstalledCopyAppliesASavedFalseWhenTheWindowLoads()
    {
        // As it always has: loading a saved false updates the sign-in registration.
        await _store.UpdateAsync(latest => latest.RunOnStartup = false);
        var registration = new RecordingStartupRegistration();
        var group = new DesktopSettingsViewModel(_store, new IgnoringShellOpener(), NullLogger<DesktopSettingsViewModel>.Instance, registration);

        await group.LoadAsync();

        Assert.Equal([false], registration.Updates);
    }

    private sealed class GroupFolders : IAppFolders
    {
        public GroupFolders(string folder)
        {
            SettingsFolder = folder;
            DataFolder = folder;
            DefaultDownloadFolder = Path.Combine(folder, "Downloads");
        }

        public string SettingsFolder { get; }

        public string DataFolder { get; }

        public string DefaultDownloadFolder { get; }
    }

    private sealed class IgnoringShellOpener : IShellOpener
    {
        public void Open(string target) { }

        public void OpenFolder(string folderPath) { }
    }

    private sealed class FailingShellOpener : IShellOpener
    {
        public void Open(string target) => throw new IOException("no opener");

        public void OpenFolder(string folderPath) => throw new IOException("no opener");
    }

    private sealed class RecordingStartupRegistration : IStartupRegistration
    {
        public List<bool> Updates { get; } = [];

        public bool CanUpdate { get; set; } = true;

        public string ExecutableFolder { get; set; } = "/opt/PaperNexus";

        public Exception? Failure { get; set; }

        public void Update(bool enable)
        {
            if (Failure is not null)
                throw Failure;
            Updates.Add(enable);
        }
    }
}
