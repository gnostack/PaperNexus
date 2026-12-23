using Microsoft.Extensions.Logging.Abstractions;
using PaperNexus.Core;
using PaperNexus.Core.Imaging;
using Xunit;

namespace PaperNexus.Tests;

// The file each wallpaper change hands to the desktop (issue #242): always an address the desktop is
// not set to, with the file on screen left alone until the desktop took the next one.
public sealed class CurrentWallpaperFilesTests : IDisposable
{
    private readonly string _pictures = Directory.CreateTempSubdirectory("PaperNexus_Pictures_").FullName;
    private readonly string _data = Directory.CreateTempSubdirectory("PaperNexus_Current_").FullName;
    private readonly SettingsStore _store = TestHelpers.CreateSettingsStore();
    private readonly Desktop _desktop;
    private readonly SwitchWallpaper _switcher;

    public CurrentWallpaperFilesTests()
    {
        _desktop = new Desktop(_data);
        _switcher = new SwitchWallpaper(NullLogger<SwitchWallpaper>.Instance, _desktop, _store, new TestAppFolders(_data), TestSettingRules.Desktop);
    }

    public void Dispose()
    {
        foreach (var folder in new[] { _pictures, _data })
        {
            try { Directory.Delete(folder, true); }
            catch { }
        }
        TestHelpers.DeleteSettingsStore(_store);
    }

    private string Picture(string name, byte r = 100)
    {
        var path = Path.Combine(_pictures, name);
        TestHelpers.CreateSmallPng(path, r: r);
        return path;
    }

    // A file already in the data folder when the app starts, with content of its own.
    private string Existing(string name, int minutesOld = 0)
    {
        var path = Path.Combine(_data, name);
        File.WriteAllText(path, name);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-minutesOld));
        return path;
    }

    private string[] Files() => Directory.GetFiles(_data).Order().ToArray();

    [Fact]
    public async Task EachChange_HasANewAddress_AndKeepsTheFileOnScreenUntilTheDesktopTookTheNext()
    {
        var small = Picture("small.png");
        var other = Picture("other.png", r: 10);
        var huge = Path.Combine(_pictures, "huge.png");
        TestHelpers.CreateOversizedPng(huge);

        // PNG, PNG, JPEG, PNG
        foreach (var picture in new[] { small, other, huge, small })
            await _switcher.SwitchToSpecificAsync(picture);

        Assert.Equal([".png", ".png", ".jpg", ".png"], _desktop.Addresses.Select(a => Path.GetExtension(a)));
        for (var i = 1; i < _desktop.Addresses.Count; i++)
            Assert.NotEqual(_desktop.Addresses[i - 1], _desktop.Addresses[i]);
        Assert.True(_desktop.ShownFileWasIntactAtEveryChange);
        Assert.Equal([_desktop.Addresses[^1]], Files());
    }

    // GNOME Shell keeps a monitor for each address it was ever given, so the names must repeat.
    [Fact]
    public async Task ManyChanges_UseTwoNamesInTurn()
    {
        Existing("current.1.png");
        var picture = Picture("a.png");

        for (var i = 0; i < 6; i++)
            await _switcher.SwitchToSpecificAsync(picture);

        var names = _desktop.Addresses.Select(a => Path.GetFileName(a));
        Assert.Equal(["current.2.png", "current.1.png", "current.2.png", "current.1.png", "current.2.png", "current.1.png"], names);
    }

    // The files an earlier run left. Which one the desktop shows is not known, so none is reused.
    [Theory]
    [InlineData("current.png")]
    [InlineData("current.jpg")]
    [InlineData("current.1.png")]
    [InlineData("current.2.jpg")]
    [InlineData("current.1.png", "current.2.png")]
    [InlineData("current.1.jpg", "current.2.png")]
    [InlineData("current.png", "current.1.png")]
    public async Task FilesLeftByAnEarlierRun_AreNeverReused_AndGoAfterTheChange(params string[] left)
    {
        var existing = left.Select(name => Existing(name)).ToArray();

        await _switcher.SwitchToSpecificAsync(Picture("a.png"));

        var address = Assert.Single(_desktop.Addresses);
        Assert.DoesNotContain(address, existing);
        Assert.Equal(existing.Order(), _desktop.FilesAtLastChange.Except([address]).Order());
        Assert.Equal([address], Files());
    }

    // After a Factory Reset the desktop is still set to the deleted file, whose number is not known.
    [Fact]
    public async Task WithNoFileLeft_TheAddressIsNoneOfTheUsualOnes()
    {
        await _switcher.SwitchToSpecificAsync(Picture("a.png"));

        var number = long.Parse(Path.GetFileName(_desktop.Addresses[0]).Split('.')[1]);
        Assert.True(number > 1_000_000, $"number was {number}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARefusedOrFailedChange_LeavesTheFileOnScreen_AndNothingElse(bool throws)
    {
        var picture = Picture("a.png");
        await _switcher.SwitchToSpecificAsync(picture);
        var shown = _desktop.Addresses[0];
        var bytes = File.ReadAllBytes(shown);
        _desktop.Refuses = !throws;
        _desktop.Throws = throws;

        await Assert.ThrowsAnyAsync<Exception>(() => _switcher.SwitchToSpecificAsync(picture));

        Assert.Equal([shown], Files());
        Assert.Equal(bytes, File.ReadAllBytes(shown));

        _desktop.Refuses = _desktop.Throws = false;
        await _switcher.SwitchToSpecificAsync(picture);
        Assert.Equal([_desktop.Addresses[^1]], Files());
        Assert.NotEqual(shown, _desktop.Addresses[^1]);
    }

    // The disk fills up half way (5 December 2026: the file on screen was left empty).
    [Fact]
    public async Task AWriteThatFailsHalfWay_LeavesTheFileOnScreen_AndNoHalfPicture()
    {
        var shown = Existing("current.1.png");

        await Assert.ThrowsAsync<IOException>(
            () => CurrentWallpaperFiles.WriteAsync(_data, WallpaperFileFormat.Png, new FullDiskStream()));

        Assert.Equal([shown], Files());
        Assert.Equal("current.1.png", File.ReadAllText(shown));
    }

    [Fact]
    public async Task AHalfPictureFromAStoppedApp_IsNeverRead_AndTheNextChangeReplacesIt()
    {
        var shown = Existing("current.1.png", minutesOld: 5);
        Existing("current.partial");
        Assert.Equal(shown, CurrentWallpaperFiles.Find(_data));

        await _switcher.SwitchToSpecificAsync(Picture("a.png"));

        Assert.Equal([Path.Combine(_data, "current.2.png")], Files());
    }

    [Fact]
    public void Find_GivesTheNewestPicture_OrNull()
    {
        Assert.Null(CurrentWallpaperFiles.Find(_data));
        Assert.Null(CurrentWallpaperFiles.Find(Path.Combine(_data, "missing")));

        Existing("current.2.png", minutesOld: 30);
        var newest = Existing("current.1.jpg", minutesOld: 1);

        Assert.Equal(newest, CurrentWallpaperFiles.Find(_data));
    }

    // Stands in for a desktop: remembers the address it was set to, and checks at each change that
    // the file it still shows has not been touched.
    private sealed class Desktop(string dataFolder) : IWallpaperApplier
    {
        private byte[]? _shown;

        public List<string> Addresses { get; } = [];

        public string[] FilesAtLastChange { get; private set; } = [];

        public bool ShownFileWasIntactAtEveryChange { get; private set; } = true;

        public bool Refuses { get; set; }

        public bool Throws { get; set; }

        public bool CanSetWallpaper => true;

        public WallpaperCanvas? GetCanvas() => null;

        public bool SetWallpaper(string wallpaperPath)
        {
            if (Throws)
                throw new IOException("the device failed");
            if (Refuses)
                return false;
            if (_shown is not null)
            {
                var intact = File.Exists(Addresses[^1]) && File.ReadAllBytes(Addresses[^1]).AsSpan().SequenceEqual(_shown);
                ShownFileWasIntactAtEveryChange &= intact;
            }
            _shown = File.ReadAllBytes(wallpaperPath);
            Addresses.Add(wallpaperPath);
            FilesAtLastChange = Directory.GetFiles(dataFolder);
            return true;
        }

        public void ApplyFillStyle(WallpaperFillStyle style) { }
    }

    // Gives some bytes, then fails the copy the way a full disk does.
    private sealed class FullDiskStream : MemoryStream
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await destination.WriteAsync(new byte[200_000], cancellationToken);
            throw new IOException("No space left on device");
        }
    }
}
