# Platform Support

PaperNexus runs on Windows and Linux from one `net10.0` desktop host, `PaperNexus`, built on
the shared class library `PaperNexus.Shared`. Every place the two operating systems differ is
isolated in the desktop host's `PaperNexus/Core/Platform/`; no other file may call a
Windows-only API, hardcode `.exe`, or compare paths case-insensitively.

## The shared library and its host interfaces

`PaperNexus.Shared` holds the code both devices use (it is also the base of the Android
host `PaperNexus.Android`, issue #203; see `docs/android.md`). It has no operating-system-specific code and never references
`Avalonia.Desktop`. What only a host knows reaches it through interfaces it receives by
constructor injection; each host's implementations live beside the code they wrap and
register through `IAddSingleton<T>` (the phone's are in `PaperNexus.Android/Platform/`):

| Shared interface | Used by | Desktop implementation | Phone implementation |
| --- | --- | --- | --- |
| `IAppFolders` | `SettingsStore`, `SwitchWallpaper`, `JobTimerStore`, `WallpaperConfigViewModel`; the logger's folder | `DesktopAppFolders` (`PlatformPaths.cs`): settings in the default install directory, `current.*`/`timers.json`/`logs/` beside the executable (`AppContext.BaseDirectory`), downloads in `Pictures/PaperNexus` | `AndroidAppFolders`: settings in the files folder, everything else in the no-backup folder |
| `IAppInfo` | `WallpaperConfigViewModel`, `AboutViewModel`, `DebugSettingsViewModel` | `DesktopAppInfo`: `App.AppVersion`, `--debug` | `AndroidAppInfo`: "v" and the major number of the package's version name (`AppVersionLabel`); never started in debug mode |
| `IShellOpener` | `WallpaperConfigViewModel`, `AboutViewModel`, `DesktopSettingsViewModel` | `DesktopShellOpener` (`ShellOpener.cs`) | `AndroidShellOpener`: a web address opens in the browser; no folders |
| `IStartupRegistration` (optional) | `DesktopSettingsViewModel` | `DesktopIntegration` (`DesktopIntegration.cs`): writes only from the installed copy; `CanUpdate` is false in any other copy | none (decision 8) |
| `IDeviceSettingRules` | `SwitchWallpaper` (whether to draw a title), `SlideshowSettingsViewModel` (the fill styles, the interval units and their numbers, the fastest schedule) | `DesktopSettingRules`: draws the title, all six fill styles, every interval unit with `SlideshowSchedule.IntervalRules`' ranges, no fastest schedule, no Exact timing | `AndroidSettingRules`: never draws a title, five fill styles (no Span), minutes picked from 15, 20 and 30 then hours to years, nothing faster than every 15 minutes, Exact timing |
| `IFactoryReset` | `DebugSettingsViewModel` | `DesktopFactoryReset`: deletes `settings.json`, `current.*`, `timers.json` and `logs/`, relaunches with the same arguments except `--startup`, so the new copy shows its window | `AndroidFactoryReset`: deletes the same files (`AppDataReset`), keeps the pictures, restarts the launcher task in a new process |
| `IDeviceEasterEggs` | `SecretsViewModel` | `DesktopEasterEggs`: the whole catalog | `AndroidDeviceEasterEggs`: three eggs (no Fleeting Words, no Hexspeak); the Konami and version hints worded for the phone |
| `IWallpaperApplier` | `SwitchWallpaper`, `CurrentWallpaperViewModel`, `BackgroundWork` (the phone's long-press menu checks `CanSetWallpaper`) | `WallpaperApplier` (`NativeMethods.cs`): no canvas, always allowed | `AndroidWallpaperApplier`: `WallpaperManager`, both screens, a screen-shaped canvas |
| `ICheckForUpdates` (optional) | `WallpaperConfigViewModel` | `AutoUpdateService` | none (decision 8) |
| `IExactTimingPermission` (optional) | `SlideshowSettingsViewModel` (the Exact timing switch), `BackgroundWork` | none: no Exact timing setting (`IDeviceSettingRules.OffersExactTiming` is false) | `AndroidExactTimingPermission`: "Alarms & reminders" (issue #203, step 5) |
| `IBackgroundScheduler` (optional) | `BackgroundWork` | none: the slideshow and the downloads run on timers in its own process (`AddInProcessSchedules`) | `AndroidBackgroundScheduler`: the slideshow's alarm and the download job (issue #203, step 5) |

`ISettingsStore` (shared, not a host interface) raises `Saved` after each successful update; the
download work is `IDownloadWallpapers` (all sources, or only the due ones) and its in-process timer
`DownloadSchedule`, which the desktop runs through `AddInProcessSchedules`.

An optional interface is one a host may lack: the phone has no run-at-sign-in and updates
through the store, so it registers neither, and the view model skips the call or reports the
service as unavailable.

`IWallpaperApplier.GetCanvas()` says who fits the picture to the screen. The desktop answers
`null`: the switcher writes the picture at its own size with the title against its edges, and
the operating system fits it from the fill style, as it always has. The phone answers with a
`WallpaperCanvas`, and the switcher draws the picture onto it for the fill style; the phone draws
no title (see `docs/android.md`). A wallpaper the device refuses (`SetWallpaper`
returns false) is never recorded as current, on either device.

## The platform layer

| File | Concern | Windows | Linux |
| --- | --- | --- | --- |
| `PlatformPaths.cs` | Executable name, install directory, path comparison, execute bit | `PaperNexus.exe`, `%LOCALAPPDATA%`, case-insensitive compare | `PaperNexus`, `~/.local/share`, case-sensitive compare, `chmod +x` |
| `SingleInstance.cs` | One running copy, plus "show the window" from a second launch | Named `Mutex` + named `EventWaitHandle` | Unix domain socket in `$XDG_RUNTIME_DIR` |
| `InstallLocation.cs` | Whether the running executable is the installed copy | `.installed` beside the exe, or the default install path | same |
| `DesktopIntegration.cs` | The one owner of the launcher and sign-in entries; writes only from the installed copy | Run key | launcher + autostart entry |
| `StartupRegistration.cs` | Launch at login | `HKCU\...\CurrentVersion\Run` | `~/.config/autostart/PaperNexus.desktop` |
| `IWallpaperBackend.cs`, `LinuxWallpaperBackend.cs`, `NativeMethods.cs` | Setting the desktop wallpaper and its fill style | `SystemParametersInfo` + `HKCU\Control Panel\Desktop` | KDE Plasma / GNOME / generic setters |
| `LinuxDesktop.cs` | Desktop environment detection, running helper commands | not used | `XDG_CURRENT_DESKTOP` etc., then process-name inference |
| `DesktopEntry.cs` | Application launcher and icon so the app can be pinned | not used (icon comes from the executable's own resources) | `~/.local/share/applications/PaperNexus.desktop` + hicolor icon |
| `ShellOpener.cs` | Opening folders, URLs, and relaunching the app | `explorer.exe`, shell execute | `xdg-open`, shell execute |

`WallpaperApplier` remains the single type registered for `IWallpaperApplier` (the interface
lives in `PaperNexus.Shared`), so the
`IAddSingleton<T>` auto-discovery in `Bootstrapper` still resolves exactly one
implementation; it selects a backend in its constructor rather than being replaced.

## Setting the wallpaper on Linux

There is no cross-desktop API, so `LinuxWallpaperBackend` dispatches on the detected desktop:

- **KDE Plasma** (the SteamOS Desktop Mode shell) - a JavaScript snippet passed to
  `org.kde.PlasmaShell.evaluateScript` over D-Bus, tried against `qdbus6`, `qdbus-qt6`,
  `qdbus`, then `qdbus-qt5`. Falls back to `plasma-apply-wallpaperimage`, which sets the
  image but not the fill mode.
- **GNOME** - `gsettings` keys under `org.gnome.desktop.background`. Both `picture-uri` and
  `picture-uri-dark` are written, otherwise the wallpaper appears unchanged under the dark
  colour scheme.
- **Anything else** - `feh`, then `xwallpaper`, then `swaybg` if installed.

When a switch fails the backend logs a warning naming the detected desktop, and each
attempted mechanism logs at debug level (which `--debug` enables) saying whether the helper
was found and whether it succeeded. That matters because the failure mode is otherwise
silent: the wallpaper simply does not change. Log growth is bounded regardless - `FileLogger`
rotates at 5 MB and keeps one previous generation, so the logs directory cannot exceed
about 10 MB.

`swaybg` runs for as long as the wallpaper is displayed, so the backend keeps its process and
terminates the old instance only after the replacement is running.

`ApplyFillStyle` only remembers the style; `SetWallpaper` sends it with the picture, so one change of
the wallpaper is one change on screen. On GNOME `picture-options` is set after the addresses, or the
old picture would show in the new style first.

### A new address for every change

Read this before touching `CurrentWallpaperFiles`, `LinuxWallpaperBackend` or the order in
`SwitchWallpaper.ApplyWallpaperAsync` (issue #242). Three rules:

1. **Every change has an address the desktop is not set to.** The processed wallpaper is
   `current.<number>.png` or `.jpg`, with the first number no picture in the data folder has, so in
   normal use 1 and 2 take turns. It is not known which file an earlier run left on screen, so none
   is reused: files left by a crash, and `current.png` or `current.jpg` from older versions, only push
   the number up until the next change deletes them. With no file left (a Factory Reset) the desktop
   may still be set to 1 or 2, so the time is the number once. Names repeat on purpose: GNOME Shell
   keeps a file monitor for every address it was ever given until the person signs out.
2. **The address is set once and never emptied.**
3. **The file on screen is never rewritten, and goes last.** The new picture is written as
   `current.partial`, flushed to the disk and renamed; the old file is deleted after `SetWallpaper`
   returned true. A full disk, a refusal, an exception or a crash leaves the old file as it was; a
   refused picture's file is deleted.

Why, from the desktops' own code:

- **KDE Plasma** (plasma-workspace 6.2.5 and 6.4.3, `MediaProxy`, `ImageStackView.qml`; read, not
  observed) does nothing when the stored `Image` is the same, so rule 1. When `Image` is emptied,
  `MediaProxy::setSource` moves to the default wallpaper without dropping its file watch on the old
  picture. The app used to write `current.png` or, above 16 MB, `current.jpg`, and delete the other:
  the write fired a watch left from earlier, Plasma reloaded the picture it was still set to, and when
  that file was already deleted it showed the failed picture's background, plain white, for about a
  second. With the address set directly, `setSource` drops the watch on the old file and adds one on
  the new, so a name used again two changes later is neither watched nor cached (the picture item has
  `cache: false`). The old file is safe to delete once `evaluateScript` returned: the script has
  already moved every desktop to the new address, the reload it queued runs before anything that
  happens later, and the picture on screen is held in memory until the new one has faded in.
- **GNOME Shell** (50.1, `background.js`) takes an empty address as a file, fails to load it and fades
  to the plain background color. It holds the picture on screen in memory, so its file is not needed
  once both address keys are set. Measured with the built app in an isolated GNOME Shell with a white
  background color, the most of it on screen during a change:

  | Change | Before | After |
  | --- | --- | --- |
  | PNG to PNG | 14 to 17% | 0% |
  | PNG to JPEG, JPEG to PNG | 89 to 100%, for 1.2 to 1.6 seconds | 0% |

- `feh` and `xwallpaper` draw the picture and exit; `swaybg` reads the new file and the instance
  showing the old one is stopped before that file goes.
- **Windows** loads the picture on every `SystemParametersInfo` call, whatever its path, and keeps its
  own copy (not run here since the names change). **Android** copies the file (`WallpaperManager.SetStream`).

Known limit: Plasma writes its settings to disk up to 10 seconds after a change (libplasma,
`Corona::requestConfigSync`). If Plasma itself crashes in that time it starts with the old address,
whose file is gone, and shows its default wallpaper until the next change.

## Pinning to the dock or task manager on Linux

A dock can only pin a `.desktop` file it knows about. With none installed, GNOME Shell and
the KDE task manager synthesise a temporary entry from the running window, and that entry
disappears when the app exits - so a pinned PaperNexus showed an icon only while running.

`DesktopEntry.Install` therefore writes both halves on every launch of the installed copy:

- `~/.local/share/applications/PaperNexus.desktop`, carrying `StartupWMClass=PaperNexus`.
- `~/.local/share/icons/hicolor/256x256/apps/papernexus.png`, downscaled from the bundled
  logo (the source asset is several megabytes and icon caches load every entry eagerly).

Three names must stay in agreement or the shell opens a second dock item beside the pinned
one: the window's `WM_CLASS`, the `StartupWMClass` key, and the `.desktop` basename. All
three are `PaperNexus`, and `DesktopEntryTests` asserts they cannot drift apart.

Installing on every launch is deliberate - it repairs installs made before the launcher
existed and corrects the `Exec` line if the install folder moves. `StartupRegistration`'s
autostart entry mirrors the same icon and `StartupWMClass` so an autostarted window
resolves to the same launcher.

## Only the installed copy registers itself

The launcher and the sign-in entry (the Linux autostart entry, the Windows Run value) name an
executable, so only the installed copy writes them (issue #211). `Program.Main` asks
`InstallLocation.IsInstalledCopy` once, before choosing a mode: the executable is the installed
copy when the install flow's `.installed` file is beside it, or when it is at the default
install path. Location alone decides - the installed executable started with `--debug` still
counts, and a build folder or a temporary folder never does. The answer survives every
relaunch the app makes: after install (the installed path), after an auto-update (the swap
script replaces only the executable and relaunches the same path with `--updated`), and after a
Factory Reset (which keeps `.installed` and relaunches the same path).

`DesktopIntegration` is the only code that writes either entry, always naming the running
copy. In any other copy it writes, creates and removes nothing; its settings window shows the
Run on startup box disabled, with the hint "Only the installed copy of PaperNexus can change
this. This copy runs from {folder}.", and leaves the setting out of its saves, because
`settings.json` lives in the default install directory and is shared with the installed copy,
which applies the saved value at its next start. The install screen saves its own Run on
startup box into `settings.json` and leaves the entry to the installed copy's first start.

To verify a change here, check the desktop's own resolution rather than the file contents,
with the app closed:

```python
from gi.repository import Gio
Gio.DesktopAppInfo.new("PaperNexus.desktop")   # must not be None
```

## Auto-update

The updater looks up a release asset named for the running platform: `PaperNexus.exe` on
Windows, `PaperNexus-linux-x64` on Linux. Integrity is verified before the binary is ever
executed:

- Windows - Authenticode signature with subject `CN=PaperNexus`.
- Linux - SHA-256 digest read from the `PaperNexus-linux-x64.sha256` sidecar asset.
  Authenticode is a PE-only format, so it cannot be used. **An update with no checksum asset
  is refused**, so the deploy workflow must keep publishing that file.

The binary swap runs from a self-deleting script - a `.bat` driven by `cmd.exe` on Windows,
a `.sh` driven by `/bin/sh` on Linux - with the same back up, move, relaunch, verify,
roll back sequence on both.

## The background host

`DesktopHostBuilder` (`PaperNexus/DesktopHostBuilder.cs`) starts the desktop's host from a plain
`HostBuilder` and adds the console log; `App` adds the services and the log file. The plain
builder brings the console lifetime that "Stopping the app" depends on.

Never go back to `Host.CreateDefaultBuilder` or `Host.CreateApplicationBuilder` (issue #283). Both
read `appsettings.json` and `PaperNexus.settings.json` from the folder the app was started in, and
watch that folder and every folder under it for changes to them. On Linux each watched folder uses
one of the account's inotify watches (`/proc/sys/fs/inotify/max_user_watches`), and the launcher,
the sign-in entry and an update all start the app in the home folder: the installed app held 65,161
of 65,536, and other programs were refused theirs. PaperNexus has no such file; its settings are
`settings.json`, read only by `SettingsStore`.

Measured on published Linux builds started in a tree of 51 folders:

| | Default builder | `DesktopHostBuilder` |
| --- | --- | --- |
| Watches requested | 51 | 0 |
| A broken `appsettings.json` or `PaperNexus.settings.json` in the starting folder | the app crashes at start | ignored |
| `appsettings.json` there with a `Logging` section | can silence the console log | ignored |
| The starting folder was deleted | the app crashes at start | starts |

The app's log file holds the same entries at the same levels with either builder; only the
"Content root path" line differs. The default builder's other logs (debugger, event source, and
warnings in the Windows event log) are left out: the log file already has every entry.

To count a running app's watches, read its open inotify handles; the answer should be 0:

```bash
cat /proc/<pid>/fdinfo/* | grep -c '^inotify'
```

A copy started when the account has no watches left also shows 0, because it was refused. Then
follow the requests instead, with `strace -f -e trace=inotify_add_watch`: a refused request is
shown too (`ENOSPC`), though the folders under a refused one are never asked for. Clear
`DOTNET_USE_POLLING_FILE_WATCHER` first: with it set, .NET polls and requests no watch, so a build
with the defect also shows 0. Start the copy in a small folder, never in the home folder.

## Stopping the app

The tray's Exit and a stop request run the same exit, `App.ExitApplication`, once (issue #236).
On Linux a stop request is SIGTERM (a sign-out, a service manager), SIGINT (Ctrl+C on
`dotnet run`) or SIGQUIT. The background host (`DesktopHostBuilder`) has a console lifetime,
which catches those signals, cancels the runtime's termination and only calls
`StopApplication`, expecting `Main` to return; `Main` is Avalonia's dispatcher loop, which
nothing stopped, so the app ignored the signal until it was killed. `StopRequestExit`
(`PaperNexus/StopRequestExit.cs`) follows the host's `ApplicationStopping` into
`ExitApplication` on the UI thread. A signal before the host has started (the first moments
after launch, or the install screen, which builds no host) still ends the process at once.

`ExitApplication`, in order:

1. hides the tray icon;
2. saves the settings window's changes still waiting for their half second
   (`WallpaperConfigViewModel.SavePendingAsync`): the window's own close skips that while the
   app exits, and a change made just before Exit was lost;
3. stops the host, for at most 3 seconds;
4. writes the log entries still queued: `App` creates the host's `FileLoggerProvider`, so `App`
   disposes it; the container does not dispose a provider it was handed, and `Environment.Exit`
   does not wait for its writer;
5. shuts Avalonia down and calls `Environment.Exit(0)`, so a stop request ends with status 0.

Step 4 runs before Avalonia's shutdown because the shutdown ends the UI loop the exit continues
on. Factory Reset and the auto-updater end the process with their own `Environment.Exit` and do
not take this path.

## Building and releasing

The deploy workflow publishes a self-contained single-file binary per runtime identifier
(`win-x64`, `linux-x64`) and attaches three assets to the release: the signed Windows exe,
the Linux binary, and the Linux checksum.

## Verifying a change locally

This repository is developed on Ubuntu with GNOME; SteamOS Desktop Mode (KDE Plasma) is the
Linux deployment target. To drive the real desktop from a non-graphical shell, export the
session's variables before launching:

```bash
export XDG_RUNTIME_DIR=/run/user/$(id -u)
export DBUS_SESSION_BUS_ADDRESS=unix:path=$XDG_RUNTIME_DIR/bus
export DISPLAY=:0 XAUTHORITY=$(pgrep -a Xwayland | grep -o '/run/user/[0-9]*/\.mutter-Xwaylandauth\.[A-Za-z0-9]*')
dotnet run --project PaperNexus -c Release -- --debug
```

Confirm the wallpaper actually changed by reading the desktop's own state rather than the
app's log - `gsettings get org.gnome.desktop.background picture-uri` on GNOME.

### A scratch build beside an installed copy

To run a build without touching the installed app or its files, build it in a separate clone (with
an `origin` remote) and launch it with a throwaway home: set `HOME` to an empty folder, unset
`XDG_DATA_HOME` and `XDG_CONFIG_HOME`, and point `XDG_RUNTIME_DIR` at another empty folder so its
single-instance socket does not hand the launch over to a running copy. Keep
`DBUS_SESSION_BUS_ADDRESS` on the real session bus so GNOME and accessibility still answer.
`settings.json`, the downloads, the autostart entry and the launcher then all land under the
throwaway home; a wallpaper switch still changes the real GNOME keys, so record them first (or
turn the slideshow off in the throwaway `settings.json`).

### Watching a wallpaper change on GNOME

The real desktop refuses screenshots and must not be changed for a test, so run the built app in an
isolated, headless GNOME Shell, all from installed programs:

- Give it its own `HOME`, its own `XDG_RUNTIME_DIR` (a short path: a socket path is limited to 108
  characters), a private session bus (`dbus-run-session`) and an empty stand-in system bus (a second
  `dbus-daemon --session` whose address goes in `DBUS_SYSTEM_BUS_ADDRESS`), so it reaches neither the
  real session nor the machine's login manager. Unset `DISPLAY`, `WAYLAND_DISPLAY`, `XDG_SESSION_ID`
  and the `XDG_*_HOME` variables, and set `ulimit -c 0`.
- Start `gnome-shell --headless --virtual-monitor 1920x1080 --force-animations`. Its Xwayland display
  is in the shell's own `DISPLAY` and `XAUTHORITY`.
- A small extension in the throwaway home (`~/.local/share/gnome-shell/extensions/`, turned on with
  `gsettings set org.gnome.shell enabled-extensions`) runs inside the shell: `Shell.Screenshot`'s
  `pick_color` samples the drawn frame about every 30 ms, `screenshot` saves one, and
  `Main.layoutManager._backgroundGroup` lists the layers being faded.
- Set `primary-color` to white and use pictures of plain colors far from it, so any plain background
  shows as a jump in the sampled color. A strongly noisy picture passes 16 MB and is written as JPEG.
- Run a copy of the build output (its folder is the data folder) from an empty folder, with a
  throwaway `settings.json` whose slideshow changes every 10 seconds.

KDE Plasma is not installed here and can only be read in its source.

### Screenshots and driving the window

GNOME refuses screenshots over D-Bus, but the app's windows are X11 clients of Xwayland and can be
captured one window at a time from Python, with nothing installed beyond the system's GTK and
AT-SPI bindings:

- Run Python with `GDK_BACKEND=x11` (and the session variables above), so GDK opens the X display
  rather than the Wayland one.
- Find the window through Xlib (`ctypes` on `libX11`): read the root window's `_NET_CLIENT_LIST`,
  and for each window its `_NET_WM_PID` (to pick the app's process) and `_NET_WM_NAME` (to pick
  the settings window, "Paper Nexus", or a dialog such as "Wallpaper Source").
- Capture it with `GdkX11.X11Window.foreign_new_for_display(display, xid)` and
  `Gdk.pixbuf_get_from_window(window, 0, 0, width, height)`, then `savev(path, "png", [], [])`.
  `Gdk.property_get` cannot be called from Python, hence the Xlib lookup.

Drive the window through AT-SPI (`gi.require_version('Atspi', '2.0')`): find the application whose
`get_process_id()` is the app's, walk its children, and

- press a button with `get_action_iface().do_action(0)`; a button's tooltip is its accessible
  description (and its name too when it shows only an icon), and a checkbox's label its name;
- type into a text box with `Atspi.EditableText.set_text_contents(node.get_editable_text_iface(), text)`;
- read a status or refusal line from the labels' names.

To press a tray menu entry, call the app's menu over D-Bus: the connection named
`org.kde.StatusNotifierItem-<pid>-0` exports it at the `/net/avaloniaui/dbusmenu/...` path
`busctl --user tree` lists. Call `com.canonical.dbusmenu.GetLayout` (`iias -- 0 -1 0`) first,
which also shows each entry's id (Exit is 5), then `Event` (`isvu <id> clicked s '' 0`): an
`Event` sent before any `GetLayout` is accepted and does nothing.

To stop a copy, send SIGTERM; it exits through the tray's Exit path (see "Stopping the app").

Keys sent to the window with `XSendEvent` (a `KeyPress` and a `KeyRelease`, `ctypes` on `libX11`) do
reach it: give a control the focus with its AT-SPI `grab_focus()`, then send Escape or the Konami
code. A `WM_DELETE_WINDOW` client message closes the window (a copy started with `--debug` then
exits, whatever its minimize-to-tray setting).

Pointer clicks sent through XTest do not reach the window under GNOME on Wayland. To scroll a
list, run its scroll pane's "scroll down" or "scroll up" action; to open a tab, run the page tab's
"select" action.

The accessibility tree is what a screen reader hears, so read a list's rows from it to check their
order. A list whose items panel is Avalonia's `VirtualizingStackPanel` (a `ListBox`'s default)
lists its rows in the order it built them, not in screen order: it adds each row it builds at the
end of its children, so after scrolling back up a row above is listed after the rows below it
(Avalonia 12.2.2, issues #243 and #259). The sources list uses a plain `StackPanel`; the Gallery and
Favorites use `ScreenOrderVirtualizingStackPanel`, whose accessibility object lists the built
cards in item order. Both list their rows in screen order.

Measured on a scratch build (20 pictures, issue #259): scrolled down past P11 with the scroll
pane's "scroll down" action and back to the top, Avalonia's `VirtualizingStackPanel` listed the
Gallery and Favorites as "P02 P01" with P01 above P02 on screen; `ScreenOrderVirtualizingStackPanel`
listed "P01 P02", matched the screen at every step on the way down and back up, and after
deleting the top card listed "P02 P03".

An element's accessible name is what a screen reader says for it. Avalonia 12.2.2 takes it from
`AutomationProperties.Name`, then from the element `AutomationProperties.LabeledBy` points at
(`ControlAutomationPeer`); a content control such as a tab next takes its header's text when the
header shows a `TextBlock`, and last the first text anywhere in its content
(`ContentControlAutomationPeer`). An element with no name at all is reported to AT-SPI by its class
name (`AtSpiNode.GetAccessibleName`), so in Avalonia's own behavior a node named "TabItem" or
"TabControl" has no name. `PaperNexus/Views/AccessibleNames.axaml` clears the class name of every
desktop control, so in this app such a node has an empty name. The `explicit-name` attribute is set
only on a node that has a name of its own. The settings window's tabs are named by their headers, which are plain text (issue #260; the
pattern is "Tab Headers" in `docs/ui-style-guide.md`); read them from the "page tab" nodes.

Measured on a scratch build (two sources, three pictures, issue #260): with each header a panel
holding the icon and a `TextBlock`, the tabs were named "Alpha" (the first source), "P01" and "P03"
(the first card on the page, once opened) or "TabItem" (a page not yet opened, or one with no
text). With text headers they are "Wallpaper Sources", "Favorites" and "Gallery" whichever tab is
selected and whatever the pages hold.

Measured on scratch builds of `main` and the change (issue #267), on every tab, with the interval
and the cron slideshow settings shown: 476 of the Gallery tab's nodes were layout panels named
"Grid", "Border" and the like, icon buttons were "Button", fields "TextBox", "NumericUpDown" or
"NonScrollableComboBox", and source rows "PaperNexus.ViewModels.SourceItem". Now the tab list is
"Wallpapers", every button, field, list, row and picture has the name "Accessible names" in
`docs/ui-style-guide.md` gives it, and only layout panels, scroll panes, scroll bars, closed popups
and empty text lines have no name. Startup time and Gallery scrolling were the same as `main`.

An on/off button (`OnOffButton`: the heart and the ban) is a "toggle button" node whose "checked"
state is what is saved, and each change of it is sent as `object:state-changed:checked`, which Orca
says as "pressed" or "not pressed". Avalonia 12.2.2 sends nothing when a button's words change (only
a `TextBlock` and a `ComboBox` report a changed name), so a state told by changing words is not
announced. Measured on scratch builds of `main` and the change (issue #272): the Current and Gallery
hearts were "Toggle favorite" and the ban "Ban/unban from rotation", on or off; now they are
"Favorite" and "Ban from rotation" with their state, pressing either
heart of one picture changes both, and with the settings folder made read-only a press shows the error and the state stays. The
buttons' pixels are unchanged.

A drop-down list (`NonScrollableComboBox`) is a "combo box" node. A closed Avalonia list builds no
items: it reports one chosen item but not which, because AT-SPI can only be given an item already
listed as a child (Avalonia 12.2.2, `AtSpiSelectionHandler.GetSelectedChildAsync`,
AvaloniaUI/Avalonia issue 22251). Orca then falls back to the list's name, so it said the label and
never the choice. `NonScrollableComboBoxAutomationPeer` lists the chosen item as a child while the
list is closed. That item is the closed list's only one, which Orca counted as "1 of 1", so the
list and the item both give the choice's place in the whole list. Heard with Orca 50.3 on scratch builds of `main` and the change (issue #288):

| The person | `main` | Now |
|---|---|---|
| Reaches a list | "Order, combo box" | "Order, combo box, Newest first" |
| Presses an arrow key, list closed | nothing | "Random" |
| Opens the list | "Order, combo box expanded" | the same |
| Presses an arrow key, list open | "Random, not selected" | the same |
| Chooses, or presses Escape | "Order, combo box" | "Order, combo box, Random" |
| Asks "where am I" on the list | "Order, combo box" | "Order, combo box, Newest first, 3 of 4" |
| Asks it after an arrow key, list closed | "Order, combo box" | "Random, 4 of 4" |
| Reads it object by object | "Newest first, label" | "Newest first, label", then "Newest first, list item" |

All eight lists say their choice when reached and its right place when asked, the source dialog's
Type list among them ("1 of 1", its one option) and the first, second and last of 232 fonts; the keys
were heard on the Order, Font and Position lists. A list with no choice says its label and no place.
An open list is Avalonia's own: "where am I" on the second of the 232 fonts says "2 of 18", the
items it has built, on `main` too. On Windows the list's place is also its `PositionInSet` and
`SizeOfSet` (`AutomationNode.GetPropertyValue`), not heard there yet. The windows' pixels are
unchanged. Orca hears any of this only for a control it has read down to (issue #285), so read the
window through AT-SPI before listening.

To show the slideshow settings without changing the real wallpaper, seed the throwaway
`settings.json` with a yearly schedule and an empty download folder, and put a stand-in `gsettings`
that only writes a log first on the copy's `PATH`.
