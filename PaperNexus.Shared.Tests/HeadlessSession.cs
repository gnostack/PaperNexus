using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using Xunit;

namespace PaperNexus.Tests;

// Avalonia's headless platform, for tests that put a control in a window and send it input.
// Every Avalonia object such a test uses is created and used inside Run, which runs on the
// session's own thread with a fresh application (HeadlessUnitTestSession, Avalonia 12.2.2).
//
// Each Run resets Avalonia's dispatcher before and after it (Dispatcher.ResetBeforeUnitTests),
// which forgets the thread every other test's Avalonia objects reported to. So the tests that use
// this session are one collection that xUnit runs alone, never beside another test.
public sealed class HeadlessSession : IDisposable
{
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApp));

    // Runs the test's body on the session's thread and returns what it read.
    public T Run<T>(Func<T> body)
    {
        var run = _session.Dispatch(body, CancellationToken.None);
        return run.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _session.Dispose();
    }
}

// The application each headless run starts: only the Fluent theme, which gives a window the
// template that places its content.
public sealed class HeadlessTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HeadlessCollection : ICollectionFixture<HeadlessSession>
{
    public const string Name = "Headless Avalonia";
}
