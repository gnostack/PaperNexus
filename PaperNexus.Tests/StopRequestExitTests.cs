using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace PaperNexus.Tests;

// A stop request to the background host (a SIGTERM the host's console lifetime caught, or any
// StopApplication call) runs the app's exit once (issue #236).
public class StopRequestExitTests
{
    [Fact]
    public void NoStopRequest_DoesNotExit()
    {
        var lifetime = new TestLifetime();
        var exits = 0;

        StopRequestExit.Register(lifetime, () => exits++);

        Assert.Equal(0, exits);
    }

    [Fact]
    public void StopRequest_Exits()
    {
        var lifetime = new TestLifetime();
        var exits = 0;
        StopRequestExit.Register(lifetime, () => exits++);

        lifetime.StopApplication();

        Assert.Equal(1, exits);
    }

    [Fact]
    public void SecondStopRequest_DoesNotExitAgain()
    {
        // The tray's Exit stops the host, which asks to stop again; a signal can arrive too
        var lifetime = new TestLifetime();
        var exits = 0;
        StopRequestExit.Register(lifetime, () => exits++);

        lifetime.StopApplication();
        lifetime.StopApplication();

        Assert.Equal(1, exits);
    }

    [Fact]
    public async Task HostBuiltLikeTheApp_StopRequestExits()
    {
        // The app's host comes from Host.CreateDefaultBuilder; its lifetime raises the request
        using var host = Host.CreateDefaultBuilder().Build();
        var exits = 0;
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        StopRequestExit.Register(lifetime, () => exits++);
        await host.StartAsync();

        await host.StopAsync();

        Assert.Equal(1, exits);
    }

    // The host's lifetime as far as the registration sees it: a stopping token that a stop
    // request cancels.
    private sealed class TestLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication() => _stopping.Cancel();
    }
}
