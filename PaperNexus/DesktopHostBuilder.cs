namespace PaperNexus;

// Starts the desktop's background host: the container, the hosted services and the lifetime
// StopRequestExit follows. App adds the app's own services and its log file.
internal static class DesktopHostBuilder
{
    // A plain HostBuilder, never Host.CreateDefaultBuilder (issue #283). The default builder
    // reads appsettings.json and PaperNexus.settings.json from the folder the app was started
    // in and watches that folder and every folder under it for changes to them. PaperNexus has
    // no such file, and on Linux it is started from the home folder, so it used up the
    // account's file watches and other programs were refused theirs; a broken file of either
    // name also kept the app from starting. A plain builder reads no file and watches nothing.
    //
    // It still gives the host its ConsoleLifetime, which catches the stop signals
    // (StopRequestExit). The console log is added here because local runs are followed on the
    // terminal; nothing uses the default builder's other logs (debugger, event source, Windows
    // event log).
    public static IHostBuilder Create()
    {
        return new HostBuilder()
            .ConfigureLogging(logging => logging.AddConsole());
    }
}
