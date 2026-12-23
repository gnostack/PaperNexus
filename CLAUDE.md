# CLAUDE.md - AI Assistant Guide for PaperNexus

## Project Overview

.NET 10.0 Avalonia app for automated wallpaper rotation on Windows and Linux, with an Android app in progress (issue #203). Solution: `PaperNexus.sln`, three projects plus two test projects:

- `PaperNexus.Shared` - class library (`net10.0`) with everything both devices use: settings model and store, wallpaper sources and downloads, wallpaper switching, the imaging layer, the view models, easter eggs, logging, DI helpers. No `Avalonia.Desktop` and no Windows/Linux-only API, so the Android host references it unchanged.
- `PaperNexus` - the desktop host (Windows/Linux exe): `Program`, the tray `App`, every window and dialog, install, auto-update, single instance, startup registration and the platform layer. The project, assembly and exe keep the name `PaperNexus`, because the release asset names, `WM_CLASS` and `StartupWMClass` depend on it.
- `PaperNexus.Android` - the Android host (`net10.0-android`, Android 12 / API 31 and later, application ID `com.gnostack.papernexus`): the Android application and activity, the phone's own Avalonia `App`, its screens, and its implementations of the shared host interfaces. It opens on five bottom tabs; the Current tab shows the current wallpaper and its Next and Random buttons change the home screen and lock screen wallpaper (step 3 of issue #203); Gallery and Favorites list the pictures and Current deletes one (step 4, part 1); Sources adds, edits, tests, turns on and off and deletes wallpaper sources and downloads now (step 4, part 2); Settings shows the download, slideshow and debug settings groups and About, with Secrets and three easter eggs (step 4, part 3); the slideshow and downloads run with the app closed (step 5); long-pressing the app icon offers "Next Wallpaper" and "Random Wallpaper", which change the wallpaper without opening the app (step 6, `Shortcuts/ShortcutActivity.cs`). Building it needs the .NET `android` workload and the `ANDROID_HOME` and `JAVA_HOME` environment variables, so a solution-level build does too; see `docs/android.md`.
- `PaperNexus.Shared.Tests` covers `PaperNexus.Shared`; `PaperNexus.Tests` covers the desktop host. Each references only the project it covers.

## Quick Reference

```bash
dotnet restore PaperNexus.sln
dotnet build PaperNexus.sln --configuration Release
dotnet run --project PaperNexus --configuration Release -- --debug
dotnet test --configuration Release
```

The solution build includes `PaperNexus.Android`, so it needs `ANDROID_HOME` and `JAVA_HOME` exported; `dotnet build PaperNexus` builds the desktop host alone without them. Android build, install and emulator commands are in `docs/android.md`.

**Always use `--debug` when running locally.** Without it, `dotnet run` triggers the auto-install path (copies exe to `%LOCALAPPDATA%\PaperNexus\`) and exits immediately - the window never appears directly.

After launching, monitor the background task output for runtime errors. Watch for unhandled exceptions, AVLN binding errors, or service failures.

## Repository Structure

```
PaperNexus/
├── PaperNexus.sln                       # Solution file
├── PaperNexus.Desktop.slnf              # Solution filter: everything except PaperNexus.Android
├── CLAUDE.md                            # AI assistant guide (this file)
├── .editorconfig                        # C# code style rules & diagnostics
├── .gitignore                           # Standard Visual Studio .gitignore
├── .claude/                             # Claude Code configuration
├── .github/
│   ├── scripts/
│   │   └── build-number.sh              # The build number's one rule (vN tag gives N, else the run number)
│   └── workflows/
│       ├── pull-request.yml             # PR build verification (desktop, shared, tests)
│       ├── pull-request-android.yml     # PR build of the Android host
│       ├── deploy-wallpaper-service.yml # Release builds + code signing
│       ├── package-android.yml          # The phone's .aab/.apk for each desktop release (a run artifact, never a release asset)
│       └── deploy-website.yml           # Azure Static Web Apps deploy (website/ only)
├── docs/
│   ├── ui-style-guide.md               # Avalonia AXAML patterns reference; accessible names; the wording of failures
│   ├── platform-support.md             # Windows/Linux platform layer reference; stopping the app (tray Exit, SIGTERM); local desktop verification (scratch build, screenshots, AT-SPI, tray menu over D-Bus)
│   └── android.md                      # Android host: build, emulator, Current/Gallery/Favorites/Sources tabs, bottom tabs (icons only, spoken names), keyboard, searching a list, files, wallpaper canvas, Factory Reset, no title on the wallpaper, background slideshow and downloads (read before touching alarms, jobs or the schedule rules)
├── PaperNexus.Shared/                   # Shared class library (everything both devices use)
│   ├── PaperNexus.Shared.csproj         # Declares every package; embeds RepositoryUrl
│   ├── GlobalUsings.cs                  # Project-wide usings (copy of the host's minus Platform)
│   ├── DownloadWallpapers.cs            # Wallpaper downloader (IDownloadWallpapers: all sources, or only the due ones); DownloadOutcome
│   ├── DownloadSchedule.cs              # The desktop's in-process download timer
│   ├── BackgroundWork.cs                # The phone's background slideshow and downloads: plans, runs each change and download run, records failures; the change a long-press menu entry asks for (RunShortcutChangeAsync)
│   ├── HttpWallpaperSourceService.cs    # HTTP feed client + WallpaperImage DTO
│   ├── SwitchWallpaper.cs               # Wallpaper switching logic + job wrapper
│   ├── CurrentWallpaperFiles.cs         # The processed wallpaper's files: a new address per change, the old file deleted last (issue #242)
│   ├── WallpaperLibrary.cs              # IWallpaperLibrary: list, heart, ban, delete pictures; Changed
│   ├── SourceTestProblem.cs             # Why a source's Test failed, told from the exception
│   ├── WallpaperSources.cs              # IWallpaperSources: list, add, edit, delete, on/off, check, test sources; Changed
│   ├── IWallpaperApplier.cs             # Sets the device wallpaper (host implements); WallpaperCanvas
│   ├── ICheckForUpdates.cs              # Self-update check (only a self-updating host implements)
│   ├── Assets/                          # Cinzel.ttf (embedded) + its OFL licence
│   ├── Core/                            # DI, logging, scheduling, settings, easter eggs
│   │   ├── Imaging/                    # All SkiaSharp code: decode/encode, resize, annotation, fonts, tray icons
│   │   ├── IAppFolders.cs              # Host interface: settings, data and default download folders
│   │   ├── IAppInfo.cs                 # Host interface: version label, started in debug mode
│   │   ├── IShellOpener.cs             # Host interface: open a file/URL/folder
│   │   ├── IStartupRegistration.cs     # Host interface: run at sign-in (optional)
│   │   ├── IDeviceSettingRules.cs      # Host interface: whether the wallpaper gets a title, fill styles, interval units, fastest slideshow
│   │   ├── IFactoryReset.cs            # Host interface: delete the app's data and restart
│   │   ├── IDeviceEasterEggs.cs        # Host interface: the eggs (and hints) this device's Secrets list shows
│   │   ├── EasterEggRequests.cs        # View models ask for an egg; the overlay's owner plays it
│   │   ├── KonamiGestures.cs           # Touch strokes (swipes, taps) for the Konami code on the phone
│   │   ├── LogLevelSwitch.cs           # The log level, moved at runtime by debug mode; DebugLogLevel applies it at start
│   │   ├── SlideshowSchedule.cs        # Interval-to-cron, cron validity, the schedule sentence, shortest gap, next change
│   │   ├── BackgroundPlan.cs           # What a self-scheduling device (the phone) arms next: slideshow change, download run
│   │   ├── IBackgroundScheduler.cs     # Host interface (phone only): arm the slideshow alarm and the download job; IScheduledWorkFailures
│   │   ├── AppDataReset.cs             # What Factory Reset deletes on every device (never the pictures)
│   │   ├── AppVersionLabel.cs          # "v" + major version, for the version label
│   │   ├── Bootstrapper.cs             # DI helpers, IAddSingleton<T>, AddServicesFrom()
│   │   ├── Extensions.cs               # Utility extension methods
│   │   ├── FileLogger.cs               # File-based ILogger implementation (async queue)
│   │   ├── GitHubRepository.cs         # Owner/name parsed from the build-embedded RepositoryUrl
│   │   ├── ScheduledService.cs         # ScheduledJobService base, IScheduleScopedJob, JobTimerStore
│   │   ├── SettingsStore.cs            # ISettingsStore: the only reader/writer of settings.json
│   │   └── WallpaperNexusSettings.cs   # Settings model and enums (plain data, no file access)
│   ├── ViewModels/
│   │   ├── WallpaperConfigViewModel.cs # The desktop settings window's view model (CommunityToolkit.Mvvm)
│   │   ├── SettingsGroupViewModel.cs   # Base of the settings groups: load, debounced save of own fields, status reports
│   │   ├── DownloadSettingsViewModel.cs, SlideshowSettingsViewModel.cs, AnnotationSettingsViewModel.cs,
│   │   │   DebugSettingsViewModel.cs   # The settings groups both apps share
│   │   ├── AboutViewModel.cs           # Version, version egg, report a bug, project link (both apps)
│   │   ├── SecretsViewModel.cs         # The Secrets checklist (both apps)
│   │   ├── SettingsOptions.cs          # Picker option records, SettingsStatus, SettingsQuestion
│   │   ├── CurrentWallpaperViewModel.cs # The phone's Current tab
│   │   ├── PictureListViewModel.cs     # The phone's Gallery and Favorites tabs' shared base
│   │   ├── GalleryViewModel.cs         # The phone's Gallery tab
│   │   ├── FavoritesViewModel.cs       # The phone's Favorites tab
│   │   ├── SourcesViewModel.cs         # The phone's Sources tab: rows, Download now, the open form
│   │   ├── SourceFormViewModel.cs      # The add/edit source form (desktop dialog and phone page)
│   │   ├── SourceItem.cs               # One source row (both apps)
│   │   ├── SettingsViewModel.cs        # The phone's Settings tab: the shared groups, the open picker, the line
│   │   ├── FailureSentences.cs         # Every sentence shown for an exception (both apps)
│   │   ├── DownloadSentence.cs         # What Download now says, from DownloadOutcome (both apps)
│   │   ├── ShortcutSentence.cs         # The pop-up a long-press menu entry shows, from ShortcutChangeOutcome (phone)
│   │   ├── SearchableList.cs           # A list a person can search: every row, the ones shown, the text, "no matches"; SearchableLists (both apps)
│   │   ├── SearchWords.cs              # The match rule: every typed word, any order, ignoring capitals and accents
│   │   ├── StatusLine.cs               # What an action came to (both apps): what stays, what goes; ActionStart
│   │   ├── IScrollPlace.cs             # A list view model that keeps its scroll place
│   │   ├── WallpaperDisplayName.cs     # A wallpaper's shown name from its file name
│   │   └── GalleryItem.cs              # Gallery item view model
│   └── Views/
│       ├── EasterEggOverlay.axaml(.cs) # Easter egg animation control (MainWindow and the phone's EasterEggStage)
│       ├── BackdropTap.cs              # A tap on a dimmed backdrop closes what it dims, counted on lift (dialogs, egg overlay)
│       ├── CardThumbnailHolder.cs      # Gallery thumbnails held only while a list shows the card (both apps)
│       ├── CardThumbnails.cs           # Keeps a phone list's thumbnails at the list's settled pixel width (issue #274)
│       ├── PictureFrame.cs             # 16:9 picture box (at most MaxHeight tall) so every card has the same height (both apps)
│       ├── NonEmptyNumericUpDown.cs    # Number box that keeps its number when emptied (every settings number, both apps)
│       ├── OnOffButton.cs              # A button that tells a screen reader whether it is on: the heart and the ban (both apps)
│       ├── SearchBox.axaml(.cs)        # The search box above each list (both apps)
│       ├── StatusLineView.axaml(.cs)   # The status line with the cross that closes a failure (both apps)
│       ├── StatusLineStyles.axaml      # The status line's colors (both apps)
│       ├── StatusText.cs               # The status line's words, whole in the tooltip when cut
│       └── ScreenOrderVirtualizingStackPanel.cs # Picture lists' items panel: virtualizes, screen readers hear cards in screen order (both apps)
├── PaperNexus.Shared.Tests/             # Tests for PaperNexus.Shared (xUnit)
├── PaperNexus/                          # Desktop host (Windows/Linux exe)
│   ├── PaperNexus.csproj                # References PaperNexus.Shared + Avalonia.Desktop
│   ├── App.axaml(.cs)                   # App root, tray icon, startup, DI composition
│   ├── Program.cs                       # Entry point, auto-install, single-instance, IPC
│   ├── AutoUpdateService.cs             # Silent auto-update via GitHub Releases + job wrapper
│   ├── DesktopAppInfo.cs                # IAppInfo for the desktop (App.AppVersion, --debug)
│   ├── DesktopSettingRules.cs           # IDeviceSettingRules: draws the title, all six fill styles, every interval unit, any schedule
│   ├── DesktopEasterEggs.cs             # IDeviceEasterEggs: the whole catalog
│   ├── DesktopFactoryReset.cs           # IFactoryReset: delete settings.json, current.*, timers.json, logs/; relaunch without --startup
│   ├── DesktopHostBuilder.cs            # The background host: a plain HostBuilder + console log; reads and watches no file
│   ├── StopRequestExit.cs               # A stop request to the host (SIGTERM, SIGINT, SIGQUIT) runs the tray's Exit
│   ├── ViewModels/
│   │   └── DesktopSettingsViewModel.cs  # The desktop-only settings group: folder, run on startup, minimize to tray, automatic updates
│   ├── NativeMethods.cs                 # WallpaperApplier + Windows wallpaper backend (P/Invoke)
│   ├── Assets/                          # logo.ico, logo.png
│   ├── Core/
│   │   └── Platform/                   # All Windows/Linux differences live here
│   │       ├── PlatformPaths.cs        # Executable name, install dir, Pictures, path comparison; DesktopAppFolders
│   │       ├── SingleInstance.cs       # Mutex+event (Windows) / Unix socket (Linux)
│   │       ├── InstallLocation.cs      # The one rule: is this executable the installed copy?
│   │       ├── DesktopIntegration.cs   # Owner of the launcher + sign-in entries (installed copy only); IDesktopEntryWriter
│   │       ├── StartupRegistration.cs  # Run key (Windows) / XDG autostart (Linux)
│   │       ├── IWallpaperBackend.cs    # Per-OS wallpaper backend contract
│   │       ├── LinuxWallpaperBackend.cs # KDE / GNOME / feh-xwallpaper-swaybg
│   │       ├── LinuxDesktop.cs         # Desktop detection + helper process runner
│   │       ├── DesktopEntry.cs         # XDG launcher + icon so the app can be pinned
│   │       └── ShellOpener.cs          # explorer.exe / xdg-open, app relaunch; DesktopShellOpener
│   └── Views/
│       ├── MainWindow.axaml(.cs)       # Settings window
│       ├── AccessibleNames.axaml       # App-wide styles: what a screen reader says for a control (desktop only)
│       ├── SplashScreen.axaml(.cs)     # Startup splash
│       ├── InstallScreen.axaml(.cs)    # First-run install screen
│       ├── EasterEggListDialog.axaml(.cs) # Secrets checklist
│       ├── WallpaperSourceDialog.axaml(.cs)  # Add/edit wallpaper source dialog (shows SourceFormViewModel)
│       └── NonScrollableComboBox.cs    # ComboBox that ignores scroll unless dropdown is open; tells screen readers its choice
├── PaperNexus.Tests/                    # Tests for the desktop host (xUnit)
└── PaperNexus.Android/                  # Android host (net10.0-android)
    ├── PaperNexus.Android.csproj        # References PaperNexus.Shared + Avalonia.Android; links the desktop logo
    ├── MainApplication.cs               # [Application]: label, icon, theme; builds the service container
    ├── MainActivity.cs                  # Launcher activity (AvaloniaMainActivity); fixed Java name
    ├── AndroidManifest.xml              # Hand-written activity entry: launcher, configChanges incl. assetsPaths
    ├── App.axaml(.cs)                   # The phone's Avalonia App: MainView in a bar-less NavigationPage inside PageNavigationHost
    ├── Platform/
    │   ├── AndroidAppFolders.cs        # IAppFolders: files (settings) and no_backup (everything else)
    │   ├── AndroidWallpaperApplier.cs  # IWallpaperApplier: WallpaperManager, both screens; the canvas
    │   ├── AndroidSettingRules.cs      # IDeviceSettingRules: never draws a title, five fill styles (no Span), minutes 15/20/30, every 15 minutes at most
    │   ├── AndroidAppInfo.cs           # IAppInfo: "v" + the package version name's major number
    │   ├── AndroidShellOpener.cs       # IShellOpener: web addresses open in the browser
    │   ├── AndroidFactoryReset.cs      # IFactoryReset: AppDataReset, then restart the launcher task in a new process
    │   ├── AndroidBackgroundScheduler.cs # IBackgroundScheduler: the slideshow's window alarm (plus an exact one with Exact timing), the persisted download job
    │   ├── AndroidExactTimingPermission.cs # IExactTimingPermission: exact alarms allowed; opens "Alarms & reminders" to ask
    │   ├── AndroidDeviceEasterEggs.cs  # IDeviceEasterEggs: three eggs (no Fleeting Words, no Hexspeak), phone-worded hints
    │   └── AndroidPermissions.cs       # INTERNET, SET_WALLPAPER, RECEIVE_BOOT_COMPLETED, ACCESS_NETWORK_STATE
    ├── Shortcuts/
    │   └── ShortcutActivity.cs         # "Next Wallpaper"/"Random Wallpaper" on the icon's long-press menu: shows nothing, changes, finishes (issue #203 step 6)
    ├── Background/                      # What Android starts the app for (issue #203 step 5)
    │   ├── SlideshowAlarmReceiver.cs   # A slideshow change (BackgroundWork.RunSlideshowAsync)
    │   ├── DownloadJobService.cs       # A scheduled download run (BackgroundWork.RunDownloadsAsync)
    │   └── ScheduleRestoreReceiver.cs  # Restart, app update, clock or time zone change: plan again
    ├── Views/
    │   ├── MainView.axaml(.cs)         # TabbedPage: Current, Gallery, Favorites, Sources, Settings
    │   ├── CurrentWallpaperView.axaml(.cs) # The Current tab
    │   ├── GalleryView.axaml(.cs)      # The Gallery tab
    │   ├── FavoritesView.axaml(.cs)    # The Favorites tab
    │   ├── SourcesView.axaml(.cs)      # The Sources tab
    │   ├── SourceFormPage.axaml(.cs)   # Full-screen add/edit source form (modal page); keeps above the keyboard
    │   ├── SettingsView.axaml(.cs)     # The Settings tab (and the Konami swipes)
    │   ├── SecretsPage.axaml(.cs)      # Full-screen Secrets list (modal page)
    │   ├── EasterEggStage.cs           # Screen root: the pages with the egg overlay over them
    │   ├── EasterEggPlayback.cs        # The egg playing, kept so a recreated screen continues it
    │   ├── ChoiceDialog.axaml(.cs)     # In-page list to choose one value from (the Settings pickers)
    │   ├── BackClosesDialog.cs         # Android's back closes ChoiceDialog/ConfirmationDialog while shown (issue #254)
    │   ├── BackdropTap.cs              # A tap on a dialog's dimmed page closes it when the finger lifts (issue #254)
    │   ├── KeyboardLift.cs             # Keeps the keyboard off the field being typed (form and Settings) and off the searched lists
    │   ├── SearchBoxStyles.axaml       # The search box's phone sizes
    │   ├── IconToggleSwitchTheme.axaml # Switch look without the words column (re-check on Avalonia updates)
    │   ├── PictureListStyles.axaml     # Card and picture-button styles
    │   ├── TextSizes.cs                # The app's text sizes at the phone's font size (named resources; issue #234)
    │   ├── StatusLineViewStyles.axaml  # The status line's phone sizes (the strip under a tab's list, never over it)
    │   ├── MainScreenState.cs          # Selected tab, kept for the process's lifetime
    │   ├── ListPlace.cs                # Keeps a list's scroll place in its view model
    │   └── ConfirmationDialog.axaml(.cs) # Reusable in-page question (dimmed page, centered box, optional title)
    └── Resources/
        ├── values/styles.xml           # Android theme (AppCompat, no action bar, #2B2B2B window); the long-press entries' transparent theme
        ├── values/strings.xml          # The long-press entries' labels (Android requires string resources)
        ├── xml/shortcuts.xml           # The long-press entries (static app shortcuts)
        ├── drawable/shortcut_*.xml     # The entries' adaptive icons (the Current tab's Next and Random glyphs)
        └── mipmap-anydpi-v26/icon.xml  # Adaptive launcher icon around the linked logo
```

## Key Architecture

- **MVVM** with `CommunityToolkit.Mvvm` (`[ObservableProperty]`, `[RelayCommand]`)
- **Scheduled Jobs (preferred):** `IScheduleScopedJob` - separate business logic from scheduling. Job wrapper delegates to injected interface. Run on the process's own timer by `AddInProcessSchedules()`, which the desktop calls and the phone does not (the phone's slideshow is Android's to schedule, issue #203 step 5).
- **Scheduled Jobs (legacy):** `ScheduledJobService` base class - `DownloadSchedule` extends it and calls `IDownloadWallpapers.DownloadDueAsync`. `AddInProcessSchedules` registers every `ScheduledJobService` in the assembly as a hosted service; the phone runs no in-process timer: Android starts its process for each slideshow change and download run (`IBackgroundScheduler`, `BackgroundWork`, issue #203 step 5; see `docs/android.md`). `DownloadWallpapers` itself runs nothing on a schedule.
- **DI:** `AddServicesFrom(assembly)` auto-discovers `IAddSingleton<T>` and `IAddHostedSingleton<T>` implementations; `AddInProcessSchedules(assembly)` wraps each `IScheduleScopedJob` in a hosted scheduler and hosts each `ScheduledJobService`. The desktop `App` calls both on the `PaperNexus.Shared` assembly, then on the desktop assembly; the phone's `MainApplication` calls only `AddServicesFrom`, on the shared assembly then its own. `timers.json` belongs to the `JobTimerStore` singleton, which both scheduler types receive by constructor. Screens are per-request registrations listed explicitly in `App`'s service setup (`MainWindow`, `SplashScreen`, `EasterEggListDialog`, `WallpaperConfigViewModel`, the settings groups, `AboutViewModel` and `SecretsViewModel`, plus a `Func<EasterEggListDialog>` factory); `App` resolves them from its host instead of calling `new`. These windows have no parameterless constructor, so `AVLN3001` is suppressed in the csproj and the IDE markup previewer cannot open them.
- **Host interfaces (`PaperNexus.Shared/Core/`):** shared code never calls a desktop-only type; it receives what only the host knows by constructor injection. `IAppFolders` (the folder holding `settings.json`, the data folder for `current.*`, `timers.json` and `logs/`, and the default download folder), `IAppInfo` (version label, started in debug mode), `IShellOpener` (open a file, URL or folder), `IStartupRegistration` (run at sign-in), `IDeviceSettingRules` (whether the device draws a title on the wallpaper, the fill styles it offers, the interval units and the numbers each allows, the shortest time between slideshow changes, and whether it has the Exact timing setting), `IFactoryReset` (delete the app's data and restart), `IDeviceEasterEggs` (the eggs and hints a device's Secrets list shows), plus `IWallpaperApplier` and `ICheckForUpdates`. The desktop implementations (`DesktopAppFolders`, `DesktopAppInfo`, `DesktopShellOpener`, `DesktopSettingRules`, `DesktopFactoryReset`, `DesktopEasterEggs`, `WallpaperApplier`, `AutoUpdateService`) and the phone's (`AndroidAppFolders`, `AndroidWallpaperApplier`, `AndroidSettingRules`) register through `IAddSingleton<T>`. Each host also creates the `LogLevelSwitch` its logger reads and registers it in the container. Shared code never uses `AppContext.BaseDirectory` or a Pictures folder itself: those are `DesktopAppFolders` answers. `IStartupRegistration`, `ICheckForUpdates`, `ISwitchWallpaper` and `IDownloadWallpapers` are optional view model parameters: a host without the capability registers nothing and the view model skips or reports it. A host uses only the shared project's `public` types; `InternalsVisibleTo` is granted to the test projects only.
- **Settings store (`Core/SettingsStore.cs`):** `ISettingsStore` (`LoadAsync` / `UpdateAsync(change)`) is a container singleton rooted at `IAppFolders.SettingsFolder` (the default install directory on the desktop, the app's files folder on the phone). It also fills an empty download folder with `IAppFolders.DefaultDownloadFolder`, so the settings model names no folder itself. **Nothing reaches `settings.json` except through `ISettingsStore`**, received by constructor injection; each test roots its own store in a temp directory with `TestSettingsStore` (one file, compiled by both test projects) and disposes it. `InstallScreen` runs before the container exists, so it builds its own `SettingsStore` over `DesktopAppFolders` (the same folder the container's store uses) and saves its Run on startup choice through `UpdateAsync` like every other writer. **Every change goes through `UpdateAsync`**, which reads the latest settings, applies the caller's change and writes them back under one lock; each writer sets only the fields it owns (the switcher the current wallpaper, the downloader each source's download time and the retention pruning, the sources service the list of sources, each settings group the settings it shows, the favorite/ban/delete commands their lists). There is deliberately no way to save a whole settings object read earlier: a writer that worked for seconds between its read and its save used to overwrite favorites, bans and the current wallpaper saved meanwhile. Tests put a prepared file in place with the internal `SettingsStore.WriteAsync`. `Saved` is raised with the settings as written after each successful `UpdateAsync`, once the lock is released; the phone re-derives its background scheduling from it (issue #203, step 5).
- **Settings groups (`PaperNexus.Shared/ViewModels/`):** the settings screens of both devices are built from the same groups, each a `SettingsGroupViewModel`: `DownloadSettingsViewModel`, `SlideshowSettingsViewModel` (schedule rules in `Core/SlideshowSchedule.cs`), `AnnotationSettingsViewModel`, `DebugSettingsViewModel` (debug mode's seventeen questions and Factory Reset's two, asked through `PendingQuestion`), plus groups a host adds for settings only it has: the desktop's `DesktopSettingsViewModel` (folder, run on startup, minimize to tray, automatic updates) lives in the desktop host, `MainWindow` adds it with `WallpaperConfigViewModel.AddHostGroup` and binds its controls to it directly. **A group writes only the fields it shows**, half a second after the last change, so a screen that shows fewer groups (the phone) can never write a setting it does not show. Each save reports a `SettingsStatus` the screen shows on its status line. `AboutViewModel` (version, version egg, report a bug, project link) and `SecretsViewModel` complete the settings screen. The desktop window (`WallpaperConfigViewModel`) exposes the shared ones as `Download`, `Slideshow`, `Annotation`, `Debug` and `About`. Device differences come from `IDeviceSettingRules`, never from an operating-system check.
- **Debug mode and the log:** `LogLevelSwitch` holds the log's level: debug entries while the debug mode setting is on (from the moment it is turned on; `DebugLogLevel` applies the stored setting at start) or when the desktop was started with `--debug`. `--debug` shows the setting on without saving it. Debug mode also adds the switch time under the wallpaper title and shows Factory Reset.
- **Platform Layer (`PaperNexus/Core/Platform/`, desktop host only):** Every Windows/Linux difference is isolated here - no other file may call a Windows-only API, hardcode `.exe`, or compare paths case-insensitively. See `docs/platform-support.md`.
- **Imaging Layer (`PaperNexus.Shared/Core/Imaging/`):** All image decoding, encoding and drawing lives here - resize-to-fit, gallery thumbnails, icon scaling, the tray menu icons, wallpaper annotation, the PNG/JPEG encode, and font lookup. No other file in either project may reference SkiaSharp (the desktop host calls `ImageResizing` and `MenuIcons` for its tray and launcher icons); callers pass paths, streams and settings in and get bytes back. Tests may use SkiaSharp only to build fixture images or read dimensions.
- **Auto-Update:** Queries GitHub Releases API for the repository returned by `GitHubRepository.Current`, compares `vN` tag as integer against `Assembly.Version.Major`, downloads the per-platform asset (`PaperNexus.exe` / `PaperNexus-linux-x64`), verifies it (Authenticode on Windows, published SHA-256 on Linux), swaps via self-deleting script (`.bat` / `.sh`) with rollback.
- **Repository location (`PaperNexus.Shared/Core/GitHubRepository.cs`):** Never hardcoded. The GitHub repository is derived from the git `origin` remote at build time (`PublishRepositoryUrl` in `PaperNexus.Shared.csproj` embeds it as `AssemblyMetadata("RepositoryUrl")` in the shared assembly; the `RequireRepositoryUrl` target there fails the build without one, which also fails a desktop build), and `GitHubRepository` parses owner/name for the auto-updater and the Report Bug / project links. Build from a clone with an `origin` remote.
- **Auto-Install:** First run copies exe to the chosen install directory (default `%LOCALAPPDATA%\PaperNexus\`), migrates settings, writes a `.installed` sentinel file alongside the exe, then relaunches. On subsequent launches, `InstallLocation.IsInstalledCopy` detects the sentinel file so custom install paths (not equal to the default AppData path) are recognised correctly and the install flow is not re-triggered. The install screen saves its Run on startup box into `settings.json` and never writes the sign-in entry itself; the installed copy applies the setting at its first start.
- **Only the installed copy registers itself (issue #211):** `Program.Main` asks `InstallLocation.IsInstalledCopy` once, for every launch including `--debug`, and keeps the answer in `Program.IsInstalledCopy`. The installed copy is the executable with the `.installed` sentinel beside it, or the one at the default install path; location alone decides, so the installed executable started with `--debug` still counts. `DesktopIntegration` (registered explicitly in `App`, and the desktop's `IStartupRegistration`) is the only code that writes the launcher and the sign-in entry, through `IDesktopEntryWriter`; in any other copy - a build folder, a temporary folder - it writes, creates and removes nothing, and the settings window's Run on startup box is disabled with the hint "Only the installed copy of PaperNexus can change this. This copy runs from {folder}." and is left out of that copy's saves, because `settings.json` is shared with the installed copy.
- **Single Instance:** Named `Mutex` + `EventWaitHandle` for IPC (signals running instance to show UI).
- **Tray-only:** `ShutdownMode.OnExplicitShutdown`. Menu: "Open Settings", "Next Wallpaper", "Random Wallpaper", "Exit". Each item has a programmatically-drawn icon (`Core/Imaging/MenuIcons.cs`).
- **Background host (issue #283):** `DesktopHostBuilder.Create()` is a plain `HostBuilder` with the console log. **Never use `Host.CreateDefaultBuilder` or `Host.CreateApplicationBuilder`**: they watch every folder under the starting folder (the home folder on Linux) and use up the account's file watches. Read "The background host" in `docs/platform-support.md` before changing how the host is built, and update it when what the host adds changes.
- **Stopping (issue #236):** the tray's Exit and a stop signal run the same `App.ExitApplication`, once: it saves the settings window's waiting changes, stops the host, writes the queued log entries, then calls `Environment.Exit(0)`. The host's console lifetime catches SIGTERM, SIGINT and SIGQUIT and only calls `StopApplication`; `StopRequestExit` turns that into the exit. Read the "Stopping the app" section of `docs/platform-support.md` before changing the exit, the host's lifetime or the log writer, and update it when the exit's steps change.
- **Wallpaper Processing:** Writes to `current.<number>.png`/`.jpg` in `IAppFolders.DataFolder`, only through `CurrentWallpaperFiles`: **every change gets an address the device is not showing, the file on screen is never rewritten, and it is deleted only after the device took the next one**; a desktop backend sets the address once and never empties it (issue #242, `docs/platform-support.md`, "A new address for every change"). `WallpaperRenderer` draws the title overlay (`WallpaperAnnotator`, SkiaSharp with HarfBuzz shaping for kerning) at switch time, wrapped at spaces inside the picture less its 125 px side margins (only a single word wider than the picture can still be cut), on a device whose `IDeviceSettingRules.DrawsWallpaperTitle` is true (the desktop; the phone never draws a title). PNG (8-bit RGB) preferred; JPEG fallback stepping quality down from 97 if >16 MB. When `IWallpaperApplier.GetCanvas()` returns a `WallpaperCanvas` (the phone), the picture is drawn onto the canvas (the screen size times the wallpaper zoom) for the fill style (`WallpaperFitting`; Span draws as Fill); with `null` (the desktop) the picture keeps its size and the operating system fits it.
- **`ISwitchWallpaper`:** Exposes `WallpaperChanged`, `SwitchToNextAsync()`, `SwitchToRandomAsync()`, `SwitchToSpecificAsync()` and `HasWallpapersAsync()`. Switches run one at a time. A wallpaper the device refuses (`SetWallpaper` returns false) throws `WallpaperRefusedException`; it is not recorded as current and `WallpaperChanged` is not raised. One the device took but the settings could not record throws `WallpaperNotSavedException`.
- **Downloads:** one run at a time. Each picture is written as `<name>.download` and renamed into place when complete, the way the settings store saves; each run deletes partial files a stopped process left behind, and nothing lists a `.download` file as a picture.
- **Wallpaper Sources (JPath-based):** `HttpWallpaperSourceService` uses Newtonsoft `SelectTokens` with `ImageUrlJPath`/`TitleJPath`. **The rules for sources are `IWallpaperSources` (`PaperNexus.Shared/WallpaperSources.cs`), for both devices**: listing, adding, editing (a source that keeps its name keeps its last download time), deleting, turning on and off, the checks a source must pass (name, an https address, both JPaths, a 5-field cron; a blank cron is every hour), and Test (the same address and JPath checks, then a feed read). Names are unique ignoring case after trimming. A source is known by its `SourceKey` (name plus which of the same-named sources it is), which each `SourceItem` row carries, so an older file holding two sources of one name loads as it is and each row's edit, switch and delete act on exactly its own source. Each change is saved at once through `ISettingsStore.UpdateAsync` touching only `Sources`, and `Changed` is raised after it. **No view model or view edits `settings.Sources` itself, and the desktop settings window's save never writes sources.** The add/edit form is `SourceFormViewModel`, shown by the desktop's `WallpaperSourceDialog` and the phone's `SourceFormPage`; rows are `SourceItem`, with the edit and delete buttons on each row. Download now is `IDownloadWallpapers.DownloadAllAsync`, which returns a `DownloadOutcome` (sources tried, sources failed); `DownloadSentence` words it for both devices.
- **`NonScrollableComboBox`:** Suppresses scroll wheel unless dropdown is open - prevents accidental changes while scrolling the settings page. Its accessibility object lists the chosen item while the list is closed and gives its place among all the options, so Linux screen readers say the choice and "3 of 4" (issue #288, docs/platform-support.md).
- **`NonEmptyNumericUpDown` (`PaperNexus.Shared/Views/`):** Every settings number on both devices (retention, the interval, the favorites weight, the title's size). Avalonia's `NumericUpDown` turns an emptied box into no value; this one keeps its number through `NumericUpDown.OnCoerceValue`, so nothing is saved while the box is empty and the box shows the last saved number again once it is left (issue #262). The settings groups therefore hold plain numbers, with no rule of their own for an empty box.
- **Picture library (`PaperNexus.Shared/WallpaperLibrary.cs`):** `IWallpaperLibrary` holds the rules for listing the gallery (newest first by last write time) and the favorites (hearted order), hearting, banning and deleting pictures, for both devices. **No view model reads or writes `FavoriteWallpapers`/`BannedWallpapers` or deletes a picture file itself**; each asks the library and shows the result. One delete rule: the file, its favorite and its ban go, and deleting the current wallpaper sets the next one. The library raises `Changed` after every save (and `PicturesChanged` after a download run), so every open screen follows changes made on another; view models apply it on the thread that created them. Setting a picture as the wallpaper stays with `ISwitchWallpaper`.
- **Status line (issue #278):** every line that says what an action came to, on both apps, is a `StatusLine`; a failure stays until the person closes it or something they do afterwards works, and an action hands over its `ActionStart` so a late result does not take a failure away. **Read `docs/ui-style-guide.md`, "Status line", before adding or changing an action that reports there.**
- **Searching a list (issue #251):** the Gallery, Favorites and Sources lists of both apps are each a `SearchableList<T>` (`PaperNexus.Shared/ViewModels/`): `All` holds every row, `Shown` the ones that match, in the same order, and the screen binds to `Shown`. **Rows are added, moved, removed and refreshed only through `Change`**, which then shows exactly what matches, and a row is looked up in `All`, never in `Shown`, so a change reaches a row the search hides. `SearchableLists` says what each list is called and what a search in it looks at: a picture's title, a source's name and web address. The text lives in the view model (across tabs, until the desktop's window closes or the app ends) and is never saved; adding a source clears it. `SearchBox` (`PaperNexus.Shared/Views/`) shows it, always above the list. The filtering stays out of `IWallpaperLibrary` and `IWallpaperSources`, which know nothing of screens. See `docs/android.md`, "Searching a list", and `docs/ui-style-guide.md`, "Search box".
- **Favorites:** Heart toggle, stored in `settings.json`, excluded from retention cleanup. The Favorites tab shows one `GalleryItem` card per favorite (thumbnail, title, set-as-current and remove buttons), built by the ViewModel's `FavoritesSearch` list and sharing the Gallery's thumbnail load/dispose handlers. On the phone `CardThumbnails` loads a list's thumbnails once a layout pass has finished rather than while a card is built, because a recreated screen is first laid out against one pixel and then at the wrong scale (issue #274; docs/android.md, "The cards' pictures follow the list's width"). Every Gallery and Favorites card on both devices holds its picture in `PictureFrame` (`PaperNexus.Shared/Views/`), 16:9 of the card's width and at most 280 px tall on the desktop, so a card is the same height before and after its thumbnail loads: a card whose height followed its thumbnail made the virtualizing list jump and rebuild the cards on screen while scrolling back up (issue #239).
- **Failure sentences (`PaperNexus.Shared/ViewModels/FailureSentences.cs`):** an exception's message never reaches a screen in either app (issue #276): the phone's Release build has only resource keys in it, and it can hold a file path. A failed action logs the exception and shows a sentence from `FailureSentences`, the only place these words are written: what did not happen, then what to do. A sentence is true for every failure that can reach it, so a change or delete that got half way has its own (`WallpaperNotSavedException`, `DeleteNotSavedException`, `NextWallpaperNotSetException`). Refusals the app decides itself keep their words beside their rule. Read `docs/ui-style-guide.md`, "Failure sentences", before showing any failure.
- **Easter eggs (`Core/EasterEggs.cs`, `EasterEggSprites.cs`, `EasterEggAnimation.cs`, `PaperNexus.Shared/Views/EasterEggOverlay.axaml`):** Eggs play a retro pixel animation in a full-window overlay - auto-dismisses after ~3s, click or Esc skips (a click or tap counts when it lifts, `BackdropTap`, so Android's back swipe skips the egg without also going back, issue #264). Sprites are `'X'`/`'.'` bitmasks; motion is a pure function of (particle, frame) with no `Random` and no accumulated state, so the visuals are unit tested and can be rendered offscreen for inspection. The overlay only creates rectangles and moves them. View models ask for an egg through `EasterEggRequests` (a process singleton); `MainWindow` subscribes while open and owns the overlay, and on the phone `EasterEggStage` does (docs/android.md, "Easter eggs"; the Konami code is swiped there, `Core/KonamiGestures.cs`). Currently: Konami (burst), version-label ×5 (rise), favorite milestones (rise), word-spelling annotation hex colours (fall; played when the person types one, not when a stored one loads), plus an occasional alternate splash line. Each show carries a catalog `Id`, and `EasterEggOverlay.Play` records discovery through the injected `EasterEggProgress` service (handed to the overlay by `MainWindow`, since Avalonia creates the overlay from markup), so a new egg cannot be left out of the checklist. The **Secrets** button beside the version label opens `EasterEggListDialog`, which shows `SecretsViewModel`: a checklist of the eggs the device has (`IDeviceEasterEggs`; the desktop's are `EasterEggCatalog.All`) with progress; discovery ids persist in `settings.json` as `DiscoveredEasterEggs` and **must never be renamed** (that resets the egg to unfound for everyone). **Check these files before adding one** - the Konami egg already existed in `MainWindow.axaml.cs` and was nearly duplicated.
- **Phone long-press menu (`PaperNexus.Android/Shortcuts/ShortcutActivity.cs`, `Resources/xml/shortcuts.xml`):** the entry ids `next_wallpaper` and `random_wallpaper`, their actions, and the activity's Java name `com.gnostack.papernexus.ShortcutActivity` **must never be renamed**: an entry the person dragged out as its own home screen icon is recorded by them, and an update that drops one disables those icons for everyone (docs/android.md, "Long-press menu").
- **Startup at login:** Registry key at `HKCU\...\Run\PaperNexus` on Windows; `~/.config/autostart/PaperNexus.desktop` on Linux. Written only by the installed copy (`DesktopIntegration`).
- **Linux launcher:** `DesktopEntry` writes `~/.local/share/applications/PaperNexus.desktop` and a hicolor icon on every launch of the installed copy (`DesktopIntegration`). Required for dock pinning: without it the shell synthesises a temporary entry that vanishes when the app exits. `WM_CLASS`, `StartupWMClass`, and the `.desktop` basename must all stay `PaperNexus`.
- **Wallpaper on Linux:** No cross-desktop API - dispatches to KDE Plasma (`evaluateScript` over D-Bus), GNOME (`gsettings`), or `feh`/`xwallpaper`/`swaybg`. SteamOS Desktop Mode (KDE Plasma) is the Linux deployment target.

## Dependencies

Every package is declared once, in `PaperNexus.Shared.csproj`; the desktop host gets them through its project reference and declares only `Avalonia.Desktop` 12.2.2 (which also brings the Linux SkiaSharp native library via `Avalonia.Skia` and the HarfBuzz one via `Avalonia.HarfBuzz`). `PaperNexus.Shared.Tests` declares `Avalonia.Skia` 12.2.2 and `Avalonia.HarfBuzz` 12.2.2 for the same reason: the test runner needs those native libraries on Linux, and `PaperNexus.Shared` carries only the managed SkiaSharp. It also declares `Avalonia.Headless` 12.2.2, Avalonia's headless platform for the tests that drive a window with input (`HeadlessSession`); not `Avalonia.Headless.XUnit`, which at 12.2.2 needs xUnit v3 while the tests run on xUnit v2. Keep their versions, and `Avalonia.Headless`'s, equal to Avalonia's; Dependabot does not group the Avalonia packages, so update them together by hand when one moves. The xUnit packages are declared in both test projects.

Avalonia 12.2.2, Avalonia.Themes.Fluent 12.2.2, Avalonia.Fonts.Inter 12.2.2, CommunityToolkit.Mvvm 8.4.2, Cronos 0.13.0, CronExpressionDescriptor 2.51.0, Microsoft.Extensions.Hosting 10.0.16 (it follows the .NET major version the app targets, net10.0; Dependabot skips its major updates, and it moves to a new major with the target framework), Newtonsoft.Json 13.0.4, SkiaSharp 3.119.4 (the version Avalonia 12.2.2 renders with, so its native libraries already ship in both binaries; Dependabot ignores it, and it is updated together with Avalonia), SkiaSharp.HarfBuzz 3.119.2 (text shaping for the annotation's kerning; pinned at 3.119.2 in Dependabot because later versions require a newer HarfBuzzSharp than the 8.3.1.3 native library Avalonia 12.2.2 ships - lift the pin when Avalonia moves). The Android host adds only Avalonia.Android 12.2.2, which moves with Avalonia; its Skia and HarfBuzz native libraries resolve to the same versions.

When Avalonia is updated, re-check `PaperNexus.Android/Views/IconToggleSwitchTheme.axaml` against Fluent's `ToggleSwitch.xaml` at the new version: it is a copy of that template (from 12.1.1, unchanged in 12.2.2) without the column kept for words (docs/android.md, "Switches without words"). Re-check `PaperNexus.Android/StoppedLayoutRepair.cs` too: it lays the phone's screen out again after the activity returns, because Avalonia (12.1.1, and still 12.2.2) lays it out against a one-pixel surface while the activity is stopped and does not arrange it again afterwards; once a return lays the screen out correctly without it, remove it (docs/android.md, "The screen after a return"). And re-check the one-pixel check in `PaperNexus.Shared/Views/CardThumbnails.cs` (docs/android.md, "The cards' pictures follow the list's width"). Re-check `PaperNexus.Android/Views/TextSizes.cs` as well: Avalonia 12.2.2 on Android never reads the phone's font size, so the app converts its own text sizes; if Avalonia starts scaling text itself, remove it (docs/android.md, "Font size"). Re-check `PaperNexus.Shared/Views/ScreenOrderVirtualizingStackPanel.cs` too: Avalonia 12.2.2's `VirtualizingStackPanel` adds each built row at the end of its children and its accessibility lists them in that order; once a plain `VirtualizingStackPanel` lists its rows in screen order after scrolling back up, the picture lists can return to it (docs/platform-support.md, "Screenshots and driving the window"). Re-check the first style of `PaperNexus/Views/AccessibleNames.axaml` too: Avalonia 12.2.2's `AtSpiNode.GetAccessibleName` says a control's class name when it has no name; once it says nothing, remove that style. Re-check `NonScrollableComboBoxAutomationPeer` too: once a plain closed `ComboBox` tells Orca its choice (AvaloniaUI/Avalonia issue 22251), remove it.

No `Avalonia.Diagnostics` reference: it has no 12.x release, and `AttachDevTools` was never called. Adding the visual-tree inspector back would mean pinning Avalonia to 11.x.

## Settings

`PaperNexus.Shared/Core/WallpaperNexusSettings.cs` (plain data) → `%LOCALAPPDATA%\PaperNexus\settings.json` (`~/.local/share/PaperNexus/settings.json` on Linux, the app's files folder on Android), read and written only by `SettingsStore`. Load fills defaults and repairs empty or invalid fields, and returns a fresh default instance when the file is missing or corrupt; every update writes a temp file then renames it over `settings.json`. `WallpaperNexusSettings.JsonFormat` is the on-disk JSON shape.
- `SlideshowSettings` - `Enabled` flag, schedule mode, interval (double) + `IntervalType` (Seconds/Minutes/Hours/Days/Weeks/Months/Years), cron expression, order (alphabetical/random/oldest/newest), fill style, `FavoritePriorityEnabled`, `FavoritePriorityWeight` (default: 3), `ExactTiming` (default off; only the phone shows or writes it, issue #203 step 5)
- `DownloadSettings` - folder path (empty in the model; the store fills it with the host's default: `%USERPROFILE%\Pictures\PaperNexus` on the desktop, from `PlatformPaths.DefaultPicturesDirectory`; the app's no-backup `Wallpapers` folder on the phone), `ResolutionWidth`/`ResolutionHeight`, retention days (default: 365)
- `List<WallpaperSource>` - name, URL, `ImageUrlJPath`, `TitleJPath`, cron, `IsEnabled`, `LastDownloadUtc`; defaults: "Bing Daily 4k" + "Spotlight Daily 4k"
- `AnnotationSettings` - font (default Cinzel, bundled; the picker lists every installed system family that draws as itself, never a hardcoded name list; a stored font not in the list is still listed and drawn as before), size (default 18, UI range 8–200 - an absolute point size, so a title sized for 1080p is tiny on 4K), color (#F5F5F5), position, `OutlineEnabled` (stroke width `fontSize/12` with a 1px floor, drawn as a stroke pass then a fill pass so the outline does not thin small glyphs)
- `FavoriteWallpapers`, `BannedWallpapers`, window position/size, `RunOnStartup`, `AutoUpdatesEnabled`, `DebugMode`, `AnnotateWallpaper` (default on; drawn only on a device whose `IDeviceSettingRules.DrawsWallpaperTitle` is true, so never on the phone), `MinimizeToTray`, `CurrentWallpaperPath`

## Code Style

Enforced via `.editorconfig`: .NET 10, C#, file-scoped namespaces, 4-space indent, CRLF, `var` everywhere, Allman braces (optional for single-line), PascalCase, explicit access modifiers, expression-bodied for properties/accessors/lambdas (not constructors), pattern matching preferred, `is null` preferred, `readonly` fields, no `this.`, `using` over `Dispose()`, no collection initializers.

**Button tooltips required:** Every `Button` in AXAML must have `ToolTip.Tip`. Tray `NativeMenuItem`s exempt.

**Every desktop control has an accessible name:** a control a person can reach is named for a screen reader by the words on screen, as the table in `docs/ui-style-guide.md` ("Accessible names") says for each kind: `Classes="icon"` on a button showing only an icon (its tooltip becomes its name), `AutomationProperties.LabeledBy` on a field with a label, `AutomationProperties.Name` on the rest. `PaperNexus/Views/AccessibleNames.axaml` keeps every unnamed control silent, because Avalonia's Linux accessibility otherwise announces its class name (issue #267). Apply this to every control a change adds or modifies; the fields of the install and Secrets windows predate it.

**Whole-number boxes take whole numbers only:** a `NumericUpDown` for a setting that holds a whole number sets `ParsingNumberStyle="Integer"`, so a fraction typed from a keyboard or pasted does not parse and the box returns to the saved number; with the default (`Any`) a typed `2.5` showed `3`, saved 2 or 2.5 depending on the property's type, and scheduled every 2 (issue #244). On the phone its `TextBox` also sets `TextInputOptions.ContentType="Pin"`, the digits-only keypad (`Number` adds minus, comma and period; docs/android.md, "Text input options"). Apply this to every number box a change adds or modifies.

**Short lists use a plain `StackPanel` items panel:** A `ListBox` or `ItemsControl` that holds a few rows (the sources list) sets its `ItemsPanel` to `<ItemsPanelTemplate><StackPanel/></ItemsPanelTemplate>`. Avalonia's `VirtualizingStackPanel`, a `ListBox`'s default, holds its rows in the order it built them, and Avalonia's accessibility reads that order, so a screen reader hears the rows out of order after an add or after scrolling back up (Avalonia 12.2.2, issue #243). Keep virtualization only for a list too long to build whole, such as the Gallery and Favorites.

**A button for something on or off is an `OnOffButton`:** A button whose icon or color shows a saved state (the heart, the ban) is an `OnOffButton` (`PaperNexus.Shared/Views/`) with `IsChecked` bound one way to that state and a tooltip whose words never change ("Favorite", "Ban from rotation"), so a screen reader says the state on both devices (issue #272). It looks like any other `Button`, and a press only runs the command, so after a change that failed it still shows and says what is saved. See docs/ui-style-guide.md, "On/off button".

**Number boxes use `NonEmptyNumericUpDown`:** Every number a person types is a `NonEmptyNumericUpDown` bound to a plain number in the view model, never a `NumericUpDown` or a nullable number; an emptied box keeps the last saved number (docs/ui-style-guide.md, "Number box").

**Virtualizing lists use `ScreenOrderVirtualizingStackPanel`:** A list too long to build whole (the Gallery and Favorites on both devices) sets its `ItemsPanel` to `PaperNexus.Shared/Views/ScreenOrderVirtualizingStackPanel`, never Avalonia's `VirtualizingStackPanel`. It virtualizes the same way, and its accessibility object lists the built cards in item order, so a screen reader hears them in screen order after scrolling back up, on Linux and on Android (Avalonia 12.2.2, issue #259).

**Action buttons belong on the item they act on:** Buttons or controls that require a selection (e.g. "Set as current", "Remove") should live on the row/card of the item they modify, not in a separate toolbar. Toolbars are for global actions only.

**Comments for intended behavior:** Use comments to document *why* and *what* a method or block is intended to do - especially for non-obvious logic, edge cases, and side-effect sequences.

**Local vars over inline wrapping:** Extract method call arguments into named local variables rather than nesting inline. E.g., `var current = Path.GetFullPath(x); var install = Path.GetFullPath(y); string.Equals(current, install, ...)` over `string.Equals(Path.GetFullPath(x), Path.GetFullPath(y), ...)`.

**Body blocks over expression bodies for multi-step logic:** Use `{ }` body blocks with local variables when a method or property involves more than one step. Reserve expression-bodied (`=>`) syntax for genuinely trivial single-expression members. Prefer readability over terseness.

**Suppressed diagnostics:** CS8600-CS8604, CS8618-CS8619, CA1806, CA1835, CA1848 (all `none`). `<Nullable>enable</Nullable>` is set but warnings silenced. Don't add `#nullable` annotations unless asked.

## Build & CI/CD

- **PR workflow (desktop):** `pull-request.yml` - set up .NET → restore → build (Release) → test of `PaperNexus.Desktop.slnf`, the solution filter holding the desktop host, the shared library and both test projects. Supplies the required `build` check, which a failing test fails (issue #297). GitHub-hosted runner (`ubuntu-latest`), `actions/checkout@v7`.
- **PR workflow (Android):** `pull-request-android.yml` - a separate workflow whose `build-android` job installs the `android` workload (`dotnet workload restore`; the runner image already has the Android SDK and a JDK) and builds `PaperNexus.Android` (Release). It starts on every pull request, but the job is skipped unless the pull request changes `PaperNexus.Android/`, `PaperNexus.Shared/`, the linked logo or the workflow itself. `build-android` is a required check; a skipped run counts as passed.
- **Deploy workflow:** push to `main`/tags/manual → restore and build `PaperNexus/PaperNexus.csproj` only (it publishes nothing from the Android host, so it needs no workload) → publish win-x64 and linux-x64 single-file → sign the exe, checksum the Linux binary → GitHub Release with three assets. GitHub-hosted runner (`ubuntu-latest`); signing uses `openssl` + `osslsigncode` (Linux equivalents of `New-SelfSignedCertificate`/`signtool.exe`).
- **Android package workflow:** `package-android.yml` ("Package Android App") - after each desktop release run that succeeded (`workflow_run`), builds that run's commit as `PaperNexus-android-vN.aab` and `.apk` with the same build number N (versionName `N.0.0`, versionCode `N`) and keeps them as one artifact of its own run, never as a GitHub Release asset. `workflow_dispatch` rebuilds the latest successful desktop release; a pull request that changes the workflow or `build-number.sh` runs it as a rehearsal (the pull request's code, artifact `...-rehearsal`). Debug-signed until the Play upload key exists. See docs/android.md, "Versions and the store package".
- **Version:** Default `0.0.0`, CI sets `-p:Version=$buildNum.0.0`. The build number comes only from `.github/scripts/build-number.sh <ref name> <run number>`: a `vN` tag gives N, any other ref the run number; it fails (and with it the job, before anything is published) unless the result is a whole number from 1 to 2147483647, and refuses a full `refs/...` name. The deploy workflow's Publish step calls it and passes the number to the release step as `BUILD_NUMBER` (the release tag of a non-tag run is `v$BUILD_NUMBER`); the Android package workflow calls it with the desktop release run's ref name and number; no workflow keeps its own copy of the rule. The phone's local build is `0.0.0` / versionCode 1 ("v0"). Tags use `vN` format. Auto-updater compares `Version.Major` as integer.
- **Code signing:** Self-signed cert, auto-generated on first run, stored as `SIGNING_CERTIFICATE`/`SIGNING_CERTIFICATE_PASSWORD` secrets. Requires `GH_PAT` for persistence. 5-year validity, auto-renews at 30 days remaining.
- **Publishing:** the desktop host is published; `PaperNexus.Shared.dll` is bundled inside the single-file binary, so the release assets are unchanged. `dotnet publish PaperNexus/PaperNexus.csproj -c Release -r <win-x64|linux-x64> --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false`. The Linux output is renamed to `PaperNexus-linux-x64` because the auto-updater looks the asset up by that exact name.
- **Website workflow:** `deploy-website.yml` deploys `website/` to Azure Static Web Apps on `ubuntu-latest`. Triggered only by changes under `website/`.
- **Runners:** All workflows run on GitHub-hosted `ubuntu-latest` (switched from a self-hosted runner 2026-08-24; the repo is public, so hosted minutes are free and fork pull requests never execute on private hardware). `osslsigncode` is installed per run via apt.
- **Actions maintenance:** 30-day cycle. Currently `actions/checkout@v7`, `actions/setup-dotnet@v6`. **Next update: August 29, 2026.**

## Guidelines

- .NET 10.0, Avalonia UI (not WPF), root namespace `PaperNexus` / `PaperNexus.Core` in both projects (moved files kept their namespaces)
- **Where new code goes:** anything the phone also needs goes in `PaperNexus.Shared`; anything that calls a desktop-only API, opens a `Window`, or touches install/update/tray goes in `PaperNexus`. When shared code needs a host capability, add an interface in `PaperNexus.Shared/Core/` (or a question on an existing one) and an implementation in each host registered with `IAddSingleton<T>` (the phone's live in `PaperNexus.Android/Platform/`)
- **Platform differences go in `PaperNexus/Core/Platform/`** (desktop host; `PaperNexus.Shared` has none) - read `docs/platform-support.md` before touching wallpaper setting, startup registration, single-instance, install/update paths, or any path comparison
- AXAML assets: `avares://PaperNexus/Assets/...`
- New scheduled jobs: use `IScheduleScopedJob` pattern, not `ScheduledJobService`
- Never commit secrets. Check `dotnet list package --vulnerable`.
- **Update `CLAUDE.md`** after structural/pattern changes
- **No Linear issues** for this repo
- "Remember" = update `CLAUDE.md` (not just the memory directory)
- **Merging:** Land every PR with `gh pr merge --squash --auto`. Every commit reaching `main` is signed regardless of local setup, because GitHub creates the squash commit itself and signs it with its web-flow key. Branch commits are deliberately *not* required to be signed: the ruleset's `required_signatures` rule was removed, since PRs are mandatory and the squash commit is signed either way. While that rule was active it refused the merge outright - even with `--auto` armed and all checks green - because it evaluates the branch commits before GitHub ever creates the signed squash commit.
- **Branch protection on `main`:** ruleset requires PRs, squash-only, linear history, and the `build`, `build-android` and `CodeQL` status checks on a branch that is up to date with `main`; no bypass actors (owner cannot bypass)
- **CodeQL:** code scanning default setup (`actions` + `csharp`) supplies the required `CodeQL` check. It only attaches to PRs opened *after* it was enabled. Closing and reopening an older PR does not trigger it. Push a new commit to the branch, an empty one is enough, for the check to appear.
- **Always start work on a feature branch** - never commit directly to `main`; create a descriptive branch (e.g., `feature/wallpaper-preview`, `fix/auto-update`) before making any changes
- **Comment addition tasks:** Add comments in small, focused batches (1–3 files at a time) rather than delegating all files to a single agent. Large batches risk code corruption.
- **No screen reader work:** PaperNexus is for people who can see their wallpaper. Don't test for screen readers, and don't file or fix issues about them.
- **Phone text sizes:** every text size in a phone view is one of the named size resources (`HintFontSize`, `LabelFontSize`, `BodyFontSize`, `HeadingFontSize`, `PageTitleFontSize`, `SecretMarkFontSize`) read with `DynamicResource`, never a number, so it follows the phone's font size (`TextSizes`, docs/android.md, "Font size"). A row of text beside a control wraps rather than running off the screen at Android 16's largest size (2.0).
- **Android host:** read `docs/android.md` before touching `PaperNexus.Android`, the Android build or CI steps, the phone's folders or wallpaper canvas, or driving the emulator; update it when the prerequisites, the commands, the app's structure or a measured Android behavior change. Verify Android changes on the emulator from a screenshot of the real screen.
- **Verify Linux changes against the real desktop**, not the app log - read the desktop's own state (e.g. `gsettings get org.gnome.desktop.background picture-uri`). Setup is in `docs/platform-support.md`. To capture or drive a desktop window (a scratch build under a throwaway `HOME`, GdkX11 screenshots, AT-SPI), read the "Verifying a change locally" section of `docs/platform-support.md`.
- **No system-level calls in unit tests:** Tests must never invoke real OS APIs (e.g., `NativeMethods`, registry writes, `SetDesktopWallpaper`). Use injectable interfaces with no-op test doubles (e.g., `NoOpWallpaperApplier`) to isolate from the system.
- **Avalonia objects in unit tests stay on one thread:** an Avalonia control may be used only on the thread that created it, so a test reads it before its first `await` (the continuation can run on another thread and the call throws). Do not build an Avalonia binding in a test: it delivers its values on the first thread that created an Avalonia object in the process (Avalonia 12.2.2, `Dispatcher`), which a test cannot choose, so the bound value arrives or not depending on test order. Watch the control's `PropertyChanged` instead (`NonEmptyNumericUpDownTests`). A test that needs a window and input (a click, a key) uses `HeadlessSession` (Avalonia's headless platform) and creates every Avalonia object inside its `Run`, on the session's own thread; it joins the `HeadlessCollection`, which xUnit runs alone, because each run resets Avalonia's dispatcher for the whole process (`BackdropTapTests`).
