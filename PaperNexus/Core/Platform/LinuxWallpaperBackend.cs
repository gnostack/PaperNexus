namespace PaperNexus.Core.Platform;

// Sets the desktop wallpaper on Linux. There is no cross-desktop API for this, so the
// backend dispatches to the mechanism the running desktop environment provides:
//   KDE Plasma (the SteamOS Desktop Mode shell) - a JavaScript snippet run through
//                                                 plasmashell's D-Bus evaluateScript
//   GNOME                                       - gsettings keys under org.gnome.desktop.background
//   anything else                               - feh / xwallpaper / swaybg if installed
public sealed class LinuxWallpaperBackend : IWallpaperBackend
{
    private readonly LinuxDesktopEnvironment _desktop = LinuxDesktop.Detect();
    private readonly ILogger _logger;

    // Logged once rather than on every switch: the detected desktop cannot change while the
    // app is running, and repeating it would be noise in a rotating log.
    private bool _loggedDesktop;

    public LinuxWallpaperBackend(ILogger logger)
    {
        _logger = logger;
    }

    // Set together with the picture by SetWallpaper, so one change of the wallpaper is one change on
    // screen.
    private WallpaperFillStyle _fillStyle = WallpaperFillStyle.Fill;

    public bool SetWallpaper(string wallpaperPath)
    {
        if (!File.Exists(wallpaperPath))
            return false;

        return Apply(wallpaperPath, _fillStyle);
    }

    // Only remembers the style. The switcher calls this right before SetWallpaper; setting the old
    // picture again here made every change two changes on screen (issue #242).
    public void ApplyFillStyle(WallpaperFillStyle style)
    {
        _fillStyle = style;
    }

    private bool Apply(string wallpaperPath, WallpaperFillStyle style)
    {
        if (!_loggedDesktop)
        {
            _loggedDesktop = true;
            _logger.LogInformation("Linux desktop detected as {Desktop}; wallpaper will be set via that backend.", _desktop);
        }

        var applied = _desktop switch
        {
            LinuxDesktopEnvironment.Kde => ApplyKde(wallpaperPath, style, _logger),
            LinuxDesktopEnvironment.Gnome => ApplyGnome(wallpaperPath, style, _logger),
            _ => ApplyGeneric(wallpaperPath, style),
        };

        // Warning rather than Debug: a wallpaper that silently fails to change is the whole
        // failure mode this logging exists to explain.
        if (!applied)
            _logger.LogWarning("Could not set the wallpaper on {Desktop}. Tried every mechanism for that desktop; see the attempts above.", _desktop);

        return applied;
    }

    // KDE Plasma stores the wallpaper in each containment's config and repaints only when the
    // stored value changes; every change comes with a new address (CurrentWallpaperFiles).
    //
    // Never empty the Image key. Plasma answers an empty key with its default wallpaper and forgets
    // to stop watching the file it showed; when that file was written again, it reloaded the other
    // one, and if that was just deleted it showed plain white (issue #242).
    internal static string KdeScript(string imageUri, WallpaperFillStyle style)
    {
        var fillMode = style switch
        {
            WallpaperFillStyle.Stretch => 0,
            WallpaperFillStyle.Fit => 1,
            WallpaperFillStyle.Fill => 2,
            WallpaperFillStyle.Span => 2,
            WallpaperFillStyle.Tile => 3,
            WallpaperFillStyle.Center => 6,
            _ => 2,
        };

        var script = $$"""
            var screens = desktops();
            for (var i = 0; i < screens.length; i++) {
                var desktop = screens[i];
                desktop.wallpaperPlugin = "org.kde.image";
                desktop.currentConfigGroup = Array("Wallpaper", "org.kde.image", "General");
                desktop.writeConfig("FillMode", {{fillMode}});
                desktop.writeConfig("Image", "{{imageUri}}");
            }
            """;
        return script;
    }

    private static bool ApplyKde(string wallpaperPath, WallpaperFillStyle style, ILogger logger)
    {
        var imageUri = new Uri(wallpaperPath).AbsoluteUri;
        var script = KdeScript(imageUri, style);

        // The qdbus binary is named differently across Qt versions and distributions.
        var found = false;
        foreach (var qdbus in new[] { "qdbus6", "qdbus-qt6", "qdbus", "qdbus-qt5" })
        {
            if (!LinuxDesktop.CommandExists(qdbus))
                continue;

            found = true;
            if (LinuxDesktop.Run(qdbus, "org.kde.plasmashell", "/PlasmaShell", "org.kde.PlasmaShell.evaluateScript", script))
            {
                logger.LogDebug("Set wallpaper through {Command} (plasmashell evaluateScript).", qdbus);
                return true;
            }
            logger.LogDebug("{Command} is installed but the plasmashell evaluateScript call failed.", qdbus);
        }

        if (!found)
            logger.LogDebug("No qdbus binary on PATH (looked for qdbus6, qdbus-qt6, qdbus, qdbus-qt5).");

        // Fall back to the shipped CLI tool, which sets the image but not the fill mode.
        if (LinuxDesktop.CommandExists("plasma-apply-wallpaperimage"))
        {
            var applied = LinuxDesktop.Run("plasma-apply-wallpaperimage", wallpaperPath);
            logger.LogDebug("plasma-apply-wallpaperimage {Outcome} (fill mode not applied by this tool).",
                applied ? "succeeded" : "failed");
            return applied;
        }

        logger.LogDebug("plasma-apply-wallpaperimage is not installed either.");
        return false;
    }

    // The GSettings keys GNOME reads the wallpaper from, in the order they are set. Both the light
    // and dark keys must be set, otherwise the wallpaper appears to not change under the dark
    // colour scheme.
    //
    // Never empty an address key first. GNOME Shell loads an empty address as a picture, fails, and
    // fades to its plain background color for a moment (issue #242). Every change comes with a new
    // address (CurrentWallpaperFiles), which is enough to repaint.
    //
    // The fill style goes last: set first, it would show the old picture in the new style before the
    // new picture comes.
    internal static IReadOnlyList<(string Key, string Value)> GnomeSettings(string imageUri, WallpaperFillStyle style)
    {
        var pictureOption = style switch
        {
            WallpaperFillStyle.Tile => "wallpaper",
            WallpaperFillStyle.Center => "centered",
            WallpaperFillStyle.Stretch => "stretched",
            WallpaperFillStyle.Fit => "scaled",
            WallpaperFillStyle.Fill => "zoom",
            WallpaperFillStyle.Span => "spanned",
            _ => "zoom",
        };
        return
        [
            ("picture-uri", imageUri),
            ("picture-uri-dark", imageUri),
            (GnomeFillStyleKey, pictureOption),
        ];
    }

    private const string GnomeFillStyleKey = "picture-options";

    private static bool ApplyGnome(string wallpaperPath, WallpaperFillStyle style, ILogger logger)
    {
        if (!LinuxDesktop.CommandExists("gsettings"))
        {
            logger.LogDebug("gsettings is not on PATH, so the GNOME backend cannot set the wallpaper.");
            return false;
        }

        var imageUri = new Uri(wallpaperPath).AbsoluteUri;
        const string schema = "org.gnome.desktop.background";

        // One address key is enough: a GNOME older than the dark style has no picture-uri-dark
        var applied = false;
        foreach (var (key, value) in GnomeSettings(imageUri, style))
        {
            var set = LinuxDesktop.Run("gsettings", "set", schema, key, value);
            if (key != GnomeFillStyleKey)
                applied |= set;
        }
        logger.LogDebug("gsettings picture-uri update {Outcome} (fill style {FillStyle}).",
            applied ? "succeeded" : "failed", style);
        return applied;
    }

    // swaybg runs for as long as the wallpaper is displayed, so the previous instance is
    // kept here and terminated before a replacement is started.
    private System.Diagnostics.Process? _swaybg;

    // Standalone setters used by minimal window managers. Each is tried in turn.
    private bool ApplyGeneric(string wallpaperPath, WallpaperFillStyle style)
    {
        if (LinuxDesktop.CommandExists("feh"))
        {
            var mode = style switch
            {
                WallpaperFillStyle.Tile => "--bg-tile",
                WallpaperFillStyle.Center => "--bg-center",
                WallpaperFillStyle.Stretch => "--bg-scale",
                WallpaperFillStyle.Fit => "--bg-max",
                _ => "--bg-fill",
            };
            if (LinuxDesktop.Run("feh", "--no-fehbg", mode, wallpaperPath))
                return true;
        }

        if (LinuxDesktop.CommandExists("xwallpaper"))
        {
            var mode = style switch
            {
                WallpaperFillStyle.Tile => "--tile",
                WallpaperFillStyle.Center => "--center",
                WallpaperFillStyle.Stretch => "--stretch",
                WallpaperFillStyle.Fit => "--maximize",
                _ => "--zoom",
            };
            if (LinuxDesktop.Run("xwallpaper", mode, wallpaperPath))
                return true;
        }

        if (LinuxDesktop.CommandExists("swaybg"))
        {
            var mode = style switch
            {
                WallpaperFillStyle.Tile => "tile",
                WallpaperFillStyle.Center => "center",
                WallpaperFillStyle.Stretch => "stretch",
                WallpaperFillStyle.Fit => "fit",
                _ => "fill",
            };

            var replacement = LinuxDesktop.StartDetached("swaybg", "-i", wallpaperPath, "-m", mode);
            if (replacement is null)
                return false;

            // Kill the old instance only after the replacement is up, to avoid a visible
            // gap where no wallpaper is drawn at all.
            var previous = _swaybg;
            _swaybg = replacement;
            if (previous is not null)
            {
                try { previous.Kill(entireProcessTree: true); } catch { /* already exited */ }
                previous.Dispose();
            }
            return true;
        }

        return false;
    }
}
