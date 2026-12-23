using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Xunit;

namespace PaperNexus.Tests;

// The desktop's host reads and watches nothing in the folder the app was started in (issue #283),
// and keeps the two defaults the app uses: the console lifetime and the console log.
public class DesktopHostBuilderTests
{
    [Fact]
    public void Create_ReadsNoConfigurationFile()
    {
        // A file source is what puts a watch on every folder under the starting folder
        using var host = DesktopHostBuilder.Create().Build();

        var configuration = (IConfigurationRoot)host.Services.GetRequiredService<IConfiguration>();

        var fileProviders = Flatten(configuration).OfType<FileConfigurationProvider>();
        Assert.Empty(fileProviders);
    }

    [Fact]
    public void Create_ContentRootIsTheAppsFolder()
    {
        // The default builder names the starting folder instead. The test runner's own starting
        // folder can be the app's folder, so the expected folder is asserted, not a difference.
        using var host = DesktopHostBuilder.Create().Build();

        var environment = host.Services.GetRequiredService<IHostEnvironment>();

        Assert.Equal(AppContext.BaseDirectory, environment.ContentRootPath);
    }

    [Fact]
    public void Create_KeepsTheConsoleLifetime()
    {
        // StopRequestExit depends on it: it turns a stop signal into a stop request (issue #236)
        using var host = DesktopHostBuilder.Create().Build();

        var lifetime = host.Services.GetRequiredService<IHostLifetime>();

        Assert.IsType<ConsoleLifetime>(lifetime);
    }

    [Fact]
    public void Create_LogsToTheConsoleOnly()
    {
        // The app adds its log file itself
        using var host = DesktopHostBuilder.Create().Build();

        var provider = Assert.Single(host.Services.GetServices<ILoggerProvider>());

        Assert.IsType<ConsoleLoggerProvider>(provider);
    }

    // The host puts its own configuration inside the app's as one chained provider, so the
    // sources behind a chain are looked at too.
    private static IEnumerable<IConfigurationProvider> Flatten(IConfigurationRoot root)
    {
        foreach (var provider in root.Providers)
        {
            yield return provider;
            if (provider is ChainedConfigurationProvider { Configuration: IConfigurationRoot inner })
            {
                foreach (var innerProvider in Flatten(inner))
                    yield return innerProvider;
            }
        }
    }
}
