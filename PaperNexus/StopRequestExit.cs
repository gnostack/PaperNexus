namespace PaperNexus;

// Turns the background host's stop request into the app's own exit (issue #236).
// Host.CreateDefaultBuilder gives the host a ConsoleLifetime, which catches SIGTERM, SIGINT and
// SIGQUIT on Linux, cancels the runtime's default termination and only calls StopApplication,
// expecting Main to return once the host stops. Main belongs to Avalonia's dispatcher loop,
// which nothing told to stop, so without this a stop request left the process running until it
// was killed.
internal static class StopRequestExit
{
    // Runs exit on the first stop request, whoever made it, and never again. The request
    // arrives on the thread that asked to stop (for a signal, the runtime's signal thread), so
    // exit must not assume the UI thread. The registration lasts as long as the host.
    public static void Register(IHostApplicationLifetime lifetime, Action exit)
    {
        lifetime.ThrowIfNull();
        exit.ThrowIfNull();
        var exitRequested = 0;
        lifetime.ApplicationStopping.Register(() =>
        {
            if (Interlocked.Exchange(ref exitRequested, 1) != 0)
                return;
            exit();
        });
    }
}
