using PaperNexus.Core;
using PaperNexus.Core.Imaging;

namespace PaperNexus;

// The processed current wallpaper in the data folder: current.<number>.png or .jpg, beside the
// app's other working files.
//
// Every change is written to a file name the desktop is not showing (issue #242). A Linux desktop
// tells pictures apart by their address: KDE Plasma does nothing when the same address is set
// again, and emptying the address first made both desktops drop the picture on screen (GNOME faded
// through its plain background color, Plasma could show plain white). So the file on screen is
// never rewritten, and it is deleted only after the device took the next one.
//
// Between changes one file is left, so the numbers go 1, 2, 1, 2. The few names matter: GNOME Shell
// keeps a file monitor for each address it was ever given until the person signs out.
internal static class CurrentWallpaperFiles
{
    // Files of the versions before issue #242 (current.png, current.jpg) match too, so the first
    // change after an update replaces them.
    private const string AnyFile = "current.*";

    // One fixed name, so a file a stopped process left behind is overwritten by the next change
    private const string PartialName = "current.partial";

    // The processed current wallpaper in dataFolder, or null when there is none. The desktop's
    // settings window shows it as its preview. More than one is left only when the app was stopped
    // in the middle of a change; the newest is then the best answer.
    public static string? Find(string dataFolder)
    {
        var newest = List(dataFolder)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => f.FullName)
            .FirstOrDefault();
        return newest;
    }

    // Writes the picture to a name no other picture in the folder has and returns its path. It is
    // written under the partial name, put on the disk, and renamed when complete, so a full disk or
    // a crash leaves every earlier picture as it was and never a half-written one under a name that
    // is read.
    public static async Task<string> WriteAsync(string dataFolder, WallpaperFileFormat format, Stream picture)
    {
        Directory.CreateDirectory(dataFolder);
        var partialPath = Path.Combine(dataFolder, PartialName);
        var path = Path.Combine(dataFolder, NextName(dataFolder, format));
        try
        {
            using (var file = new FileStream(partialPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true))
            {
                await picture.CopyToAsync(file).ConfigureAwait(false);
                file.Flush(flushToDisk: true);
            }
            File.Move(partialPath, path);
        }
        catch
        {
            TryDelete(partialPath);
            throw;
        }
        return path;
    }

    // Deletes every processed wallpaper except the one the device now shows. Returns the files that
    // could not be deleted (another program has one open); the next change tries them again.
    public static IReadOnlyList<string> DeleteAllExcept(string dataFolder, string shownPath)
    {
        var shownName = Path.GetFileName(shownPath);
        var left = List(dataFolder)
            .Where(f => f.Name != shownName)
            .Where(f => !TryDelete(f.FullName))
            .Select(f => f.FullName)
            .ToList();
        return left;
    }

    public static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // The first number no picture has, whatever its format. Which of several files the device shows
    // does not have to be known: none of them is reused.
    //
    // With no picture left (a Factory Reset, a file deleted by hand) the device may still be set to
    // any of the small numbers, so the time is the number once.
    private static string NextName(string dataFolder, WallpaperFileFormat format)
    {
        var taken = List(dataFolder).Select(f => f.Name.Split('.')[1]).ToHashSet();
        var number = taken.Count == 0 ? DateTimeOffset.UtcNow.ToUnixTimeSeconds() : 1;
        while (taken.Contains(number.ToString()))
            number++;

        var extension = format == WallpaperFileFormat.Png ? "png" : "jpg";
        return $"current.{number}.{extension}";
    }

    private static List<FileInfo> List(string dataFolder)
    {
        if (!Directory.Exists(dataFolder))
            return [];
        return new DirectoryInfo(dataFolder)
            .EnumerateFiles(AnyFile)
            .Where(f => f.Extension is ".png" or ".jpg")
            .ToList();
    }
}
