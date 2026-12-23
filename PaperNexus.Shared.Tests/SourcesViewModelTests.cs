using Microsoft.Extensions.Logging.Abstractions;
using PaperNexus.Core;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// The phone's Sources tab: the rows, the empty sentence, the form Add and edit open, the switch
// and delete saving at once with the desktop's sentences, Download now's sentences, and the
// rows following changes made anywhere.
public class SourcesViewModelTests : IDisposable
{
    private readonly SettingsStore _store = TestHelpers.CreateSettingsStore();
    private readonly FakeDownloader _downloader = new();

    public void Dispose() => TestHelpers.DeleteSettingsStore(_store);

    private async Task<WallpaperSources> SourcesAsync(params WallpaperSource[] sources)
    {
        await _store.WriteAsync(new WallpaperNexusSettings { Sources = [.. sources] });
        var wallpaperSources = TestHelpers.CreateWallpaperSources(_store, new FeedHandler(FeedHandler.TwoPictures));
        return wallpaperSources;
    }

    private SourcesViewModel Create(IWallpaperSources sources, IScheduledWorkFailures? failures = null)
    {
        return TestHelpers.WithoutSynchronizationContext(
            () => new SourcesViewModel(sources, _downloader, NullLogger<SourcesViewModel>.Instance, failures));
    }

    // --- A failed scheduled download (issue #203, step 5) ---

    [Fact]
    public async Task AFailedScheduledDownload_ShowsOnTheLineWhenTheTabOpens()
    {
        var failures = new FakeScheduledFailures { DownloadFailure = new DownloadOutcome(2, 1) };
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")), failures);

        await vm.EnsureLoadedAsync();

        Assert.Equal("The last scheduled download failed for 1 of 2 sources.", vm.Status.Message);
        Assert.True(vm.Status.IsError);
    }

    [Fact]
    public async Task TheLine_GoesWhenAScheduledRunWorks()
    {
        var failures = new FakeScheduledFailures { DownloadFailure = new DownloadOutcome(2, 2) };
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")), failures);
        await vm.EnsureLoadedAsync();

        failures.DownloadFailure = null;
        failures.RaiseChanged();

        await WaitUntil(() => vm.Status.Message is null);
    }

    // The background work also raises Changed for the slideshow, which is no news about downloads.
    [Fact]
    public async Task TheLine_OnceClosed_StaysAwayForThatRun_AndComesBackForTheNextFailedOne()
    {
        var failures = new FakeScheduledFailures { DownloadFailure = new DownloadOutcome(2, 1) };
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")), failures);
        await vm.EnsureLoadedAsync();
        Assert.True(vm.Status.CanClose);
        vm.Status.Clear();

        failures.RaiseChanged();
        await Task.Delay(100);
        Assert.Null(vm.Status.Message);

        failures.FailedRunAt = failures.FailedRunAt.AddHours(1);
        failures.RaiseChanged();

        await WaitUntil(() => vm.Status.Message == "The last scheduled download failed for 1 of 2 sources.");
    }

    [Fact]
    public async Task DownloadNow_IsHandedToTheBackgroundWork()
    {
        // Its one writer clears a failed scheduled run when every source worked
        var failures = new FakeScheduledFailures();
        using var vm = Create(await SourcesAsync(Source("One")), failures);
        _downloader.Outcome = new DownloadOutcome(1, 0);

        await vm.DownloadNowCommand.ExecuteAsync(null);

        Assert.Equal([new DownloadOutcome(1, 0)], failures.DownloadNows);
    }

    [Fact]
    public async Task NoFailedScheduledDownload_ShowsNoLine()
    {
        using var vm = Create(await SourcesAsync(Source("One")), new FakeScheduledFailures());

        await vm.EnsureLoadedAsync();

        Assert.Null(vm.Status.Message);
    }

    private static WallpaperSource Source(string name, bool isEnabled = true) => new()
    {
        Name = name,
        Url = $"https://{name.ToLowerInvariant()}.test/feed",
        IsEnabled = isEnabled,
    };

    [Fact]
    public async Task Lists_TheSourcesWithTheirSwitches()
    {
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two", isEnabled: false)));

        Assert.False(vm.IsEmpty);
        await vm.EnsureLoadedAsync();

        Assert.Equal(["One", "Two"], vm.Items.Select(i => i.Name));
        Assert.True(vm.Items[0].IsEnabled);
        Assert.False(vm.Items[1].IsEnabled);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task NoSources_ShowsTheEmptySentence()
    {
        using var vm = Create(await SourcesAsync());

        await vm.LoadAsync();

        Assert.True(vm.IsEmpty);
        Assert.Equal("No sources yet. Tap Add to create one.", vm.EmptyText);
    }

    [Fact]
    public async Task Add_OpensAnEmptyForm_SavingItAddsTheRowAndConfirms()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        await vm.LoadAsync();

        vm.AddCommand.Execute(null);
        var form = vm.Form;
        Assert.NotNull(form);
        Assert.True(vm.IsFormOpen);
        Assert.Equal("Add Wallpaper Source", form.Title);
        form.Name = "Lakes";
        form.Url = "https://lakes.test/feed";
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Null(vm.Form);
        await WaitUntil(() => vm.Items.Count == 2);
        Assert.Equal(["One", "Lakes"], vm.Items.Select(i => i.Name));
        Assert.Equal("Settings saved.", vm.Status.Message);
        Assert.True(vm.Status.IsSuccess);
    }

    [Fact]
    public async Task Add_RefusedSave_KeepsTheFormOpenWithWhatWasTyped()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        await vm.LoadAsync();

        vm.AddCommand.Execute(null);
        var form = vm.Form;
        form.Name = "one";
        form.Url = "https://other.test/feed";
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Same(form, vm.Form);
        Assert.Equal("A source named one already exists.", form.ErrorText);
        Assert.Single(vm.Items);
        Assert.False(vm.Status.IsShown);
    }

    [Fact]
    public async Task Edit_OpensTheFormFilledWithTheRow_SavingReplacesIt()
    {
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")));
        await vm.LoadAsync();
        var row = vm.Items[1];

        row.EditCommand.Execute(null);
        var form = vm.Form;
        Assert.Equal("Edit Wallpaper Source", form.Title);
        Assert.Equal("Two", form.Name);
        Assert.Equal("https://two.test/feed", form.Url);
        form.Name = "Rivers";
        await form.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Settings saved.", vm.Status.Message);

        // The rows are listed again on a background thread here (the tests have no screen
        // thread): a renamed source's row is inserted before the old one is removed, so the list
        // is read only as a whole and once it has settled
        await WaitUntil(() => NamesOf(vm) is ["One", "Rivers"]);
    }

    [Fact]
    public async Task Cancel_ClosesTheFormAndSavesNothing()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        await vm.LoadAsync();

        vm.AddCommand.Execute(null);
        vm.Form.Name = "Lakes";
        vm.Form.CancelCommand.Execute(null);

        Assert.Null(vm.Form);
        Assert.Single((await _store.LoadAsync()).Sources);
        Assert.False(vm.Status.IsShown);
    }

    [Fact]
    public async Task OneFormAtATime()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        await vm.LoadAsync();

        vm.AddCommand.Execute(null);
        var first = vm.Form;
        vm.Items[0].EditCommand.Execute(null);

        Assert.Same(first, vm.Form);
    }

    [Fact]
    public async Task Switch_SavesAtOnce()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        await vm.LoadAsync();

        vm.Items[0].IsEnabled = false;
        await WaitUntil(() => vm.Status.IsShown);

        Assert.False((await _store.LoadAsync()).Sources.Single().IsEnabled);
        Assert.Equal("Settings saved.", vm.Status.Message);
        Assert.False(vm.Items[0].IsEnabled);
    }

    [Fact]
    public async Task Switch_FailedSave_PutsTheSwitchBack()
    {
        var sources = new FailingWrites(await SourcesAsync(Source("One")));
        using var vm = Create(sources);
        await vm.LoadAsync();

        vm.Items[0].IsEnabled = false;
        await WaitUntil(() => vm.Status.IsShown);

        Assert.True(vm.Items[0].IsEnabled);
        Assert.Equal("Could not turn the source off. Check your free space and try again.", vm.Status.Message);
        Assert.True(vm.Status.IsError);
    }

    [Fact]
    public async Task Switch_FailedSaveTurningOn_SaysOn()
    {
        var off = Source("One");
        off.IsEnabled = false;
        using var vm = Create(new FailingWrites(await SourcesAsync(off)));
        await vm.LoadAsync();

        vm.Items[0].IsEnabled = true;
        await WaitUntil(() => vm.Status.IsShown);

        Assert.Equal("Could not turn the source on. Check your free space and try again.", vm.Status.Message);
    }

    [Fact]
    public async Task Delete_FailedSave_KeepsTheRowAndSaysSo()
    {
        using var vm = Create(new FailingWrites(await SourcesAsync(Source("One"))));
        await vm.LoadAsync();

        await vm.Items[0].DeleteCommand.ExecuteAsync(null);

        Assert.Single(vm.Items);
        Assert.Equal("Could not delete the source. Check your free space and try again.", vm.Status.Message);
        Assert.True(vm.Status.IsError);
    }

    // A failure stays (issue #278), also when a download already running then finishes.
    [Fact]
    public async Task Delete_FailedSave_StaysWhenAnEarlierDownloadFinishes()
    {
        using var vm = Create(new FailingWrites(await SourcesAsync(Source("One"))));
        await vm.LoadAsync();
        _downloader.Outcome = new DownloadOutcome(1, 0);
        _downloader.Gate = new TaskCompletionSource();
        var download = vm.DownloadNowCommand.ExecuteAsync(null);
        await vm.Items[0].DeleteCommand.ExecuteAsync(null);

        _downloader.Gate.SetResult();
        await download;

        Assert.Equal("Could not delete the source. Check your free space and try again.", vm.Status.Message);
        Assert.True(vm.Status.CanClose);
    }

    [Fact]
    public async Task Delete_RemovesTheRowWithoutAsking()
    {
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")));
        await vm.LoadAsync();

        await vm.Items[0].DeleteCommand.ExecuteAsync(null);

        Assert.Equal(["Two"], vm.Items.Select(i => i.Name));
        Assert.Equal(["Two"], (await _store.LoadAsync()).Sources.Select(s => s.Name));
        Assert.Equal("Settings saved.", vm.Status.Message);
    }

    [Fact]
    public async Task ChangeMadeElsewhere_ShowsHere()
    {
        var sources = await SourcesAsync(Source("One"));
        using var vm = Create(sources);
        await vm.LoadAsync();
        var row = vm.Items[0];

        await sources.SetEnabledAsync(new SourceKey("One", 0), false);
        await sources.AddAsync(new SourceFields("Two", "https://two.test/feed", "$[*].imageUrl", "$[*].title", "", true));
        await WaitUntil(() => vm.Items.Count == 2);

        Assert.Same(row, vm.Items[0]);
        Assert.False(row.IsEnabled);
        Assert.Equal("Two", vm.Items[1].Name);
    }

    // An older file with "Twin" and "twin": the second row's buttons change the second source and
    // leave the first untouched.
    private static WallpaperSource[] Twins() =>
    [
        new WallpaperSource { Name = "Twin", Url = "https://first.test/feed" },
        new WallpaperSource { Name = "twin", Url = "https://second.test/feed" },
    ];

    [Fact]
    public async Task Twins_DeleteOnTheSecondRow_DeletesTheSecondSource()
    {
        using var vm = Create(await SourcesAsync(Twins()));
        await vm.LoadAsync();

        await vm.Items[1].DeleteCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Items.Count == 1);

        Assert.Equal(["https://first.test/feed"], (await _store.LoadAsync()).Sources.Select(s => s.Url));
        Assert.Equal("https://first.test/feed", vm.Items.Single().Url);
    }

    [Fact]
    public async Task Twins_SwitchOnTheSecondRow_SwitchesTheSecondSource()
    {
        using var vm = Create(await SourcesAsync(Twins()));
        await vm.LoadAsync();

        vm.Items[1].IsEnabled = false;
        await WaitUntil(() => vm.Status.IsShown);

        var saved = (await _store.LoadAsync()).Sources;
        Assert.True(saved[0].IsEnabled);
        Assert.False(saved[1].IsEnabled);
        Assert.True(vm.Items[0].IsEnabled);
        Assert.False(vm.Items[1].IsEnabled);
    }

    [Fact]
    public async Task Twins_EditOnTheSecondRow_KeepingItsName_EditsTheSecondSource()
    {
        using var vm = Create(await SourcesAsync(Twins()));
        await vm.LoadAsync();

        vm.Items[1].EditCommand.Execute(null);
        var form = vm.Form;
        Assert.Equal("twin", form.Name);
        Assert.Equal("https://second.test/feed", form.Url);
        form.Url = "https://edited.test/feed";
        await form.SaveCommand.ExecuteAsync(null);

        Assert.Null(vm.Form);
        var saved = (await _store.LoadAsync()).Sources;
        Assert.Equal(["Twin", "twin"], saved.Select(s => s.Name));
        Assert.Equal(["https://first.test/feed", "https://edited.test/feed"], saved.Select(s => s.Url));
        await WaitUntil(() => vm.Items[1].Url == "https://edited.test/feed");
        Assert.Equal("https://first.test/feed", vm.Items[0].Url);
    }

    // --- Searching (issue #251) ---

    // The second twin is the only row a search shows: its switch, edit and delete act on the
    // second source, never on the first one hidden above it.
    [Fact]
    public async Task Searched_ATwinsRow_ActsOnItsOwnSource()
    {
        var other = Source("Other");
        using var vm = Create(await SourcesAsync([.. Twins(), other]));
        await vm.LoadAsync();
        await TestHelpers.SearchAsync(vm.Search, "second");
        var row = Assert.Single(vm.Items);

        row.IsEnabled = false;
        await WaitUntil(() => vm.Status.IsShown && !row.IsBusy);
        var saved = (await _store.LoadAsync()).Sources;
        Assert.Equal([true, false, true], saved.Select(s => s.IsEnabled));

        row.EditCommand.Execute(null);
        var form = vm.Form;
        Assert.Equal("https://second.test/feed", form.Url);
        form.Url = "https://second.test/edited";
        await form.SaveCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Items.SingleOrDefault()?.Url == "https://second.test/edited");
        Assert.Equal("second", vm.Search.SearchText);

        await vm.Items.Single().DeleteCommand.ExecuteAsync(null);
        saved = (await _store.LoadAsync()).Sources;
        Assert.Equal(["https://first.test/feed", "https://other.test/feed"], saved.Select(s => s.Url));
        Assert.True(vm.Search.HasNoMatches);
        Assert.Equal("No sources match \"second\".", vm.Search.NoMatchesText);
        Assert.False(vm.IsEmpty);
    }

    // Deleting the first twin while the search hides the second gives the second the first's
    // key, so its row still acts on it afterwards.
    [Fact]
    public async Task Searched_DeletingTheFirstTwin_KeepsTheHiddenSecondsRowRight()
    {
        using var vm = Create(await SourcesAsync(Twins()));
        await vm.LoadAsync();
        await TestHelpers.SearchAsync(vm.Search, "first");

        await vm.Items.Single().DeleteCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Search.All is [{ Key.Occurrence: 0 }]);
        vm.Search.ClearSearch();
        vm.Items.Single().IsEnabled = false;
        await WaitUntil(() => _store.LoadAsync().Result.Sources is [{ IsEnabled: false }]);

        Assert.Equal("https://second.test/feed", (await _store.LoadAsync()).Sources.Single().Url);
    }

    // Adding ends the search, so the new source shows with all the others.
    [Fact]
    public async Task Searched_AddingASource_ClearsTheSearch()
    {
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")));
        await vm.LoadAsync();
        await TestHelpers.SearchAsync(vm.Search, "one");

        vm.AddCommand.Execute(null);
        var form = vm.Form;
        form.Name = "Lakes";
        form.Url = "https://lakes.test/feed";
        await form.SaveCommand.ExecuteAsync(null);
        await WaitUntil(() => NamesOf(vm) is ["One", "Two", "Lakes"]);

        Assert.Equal(string.Empty, vm.Search.SearchText);
        Assert.Equal("Settings saved.", vm.Status.Message);
    }

    // Cancelling the form, and a refused save, leave the search as it was; an edit that no longer
    // matches leaves the list.
    [Fact]
    public async Task Searched_CancelKeepsTheSearch_AndAnEditThatNoLongerMatchesLeaves()
    {
        using var vm = Create(await SourcesAsync(Source("One"), Source("Two")));
        await vm.LoadAsync();
        await TestHelpers.SearchAsync(vm.Search, "one");

        vm.AddCommand.Execute(null);
        vm.Form.Name = "one";
        vm.Form.Url = "https://other.test/feed";
        await vm.Form.SaveCommand.ExecuteAsync(null);
        vm.Form.CancelCommand.Execute(null);
        Assert.Equal(["One"], NamesOf(vm));

        vm.Items.Single().EditCommand.Execute(null);
        vm.Form.Name = "Rivers";
        vm.Form.Url = "https://rivers.test/feed";
        await vm.Form.SaveCommand.ExecuteAsync(null);
        await WaitUntil(() => vm.Search.HasNoMatches);

        Assert.Equal("one", vm.Search.SearchText);
        vm.Search.ClearSearch();
        await WaitUntil(() => NamesOf(vm) is ["Rivers", "Two"]);
    }

    [Theory]
    [InlineData(2, 0, "Download complete.", StatusTone.Success)]
    [InlineData(3, 2, "Download failed for 2 of 3 sources.", StatusTone.Error)]
    [InlineData(2, 2, "Download failed: check your connection.", StatusTone.Error)]
    [InlineData(0, 0, "No enabled sources to download from.", StatusTone.Neutral)]
    public async Task DownloadNow_SaysWhatHappened(int tried, int failed, string expected, StatusTone tone)
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        _downloader.Outcome = new DownloadOutcome(tried, failed);
        _downloader.Gate = new TaskCompletionSource();

        var download = vm.DownloadNowCommand.ExecuteAsync(null);
        Assert.Equal("Downloading wallpapers...", vm.Status.Message);
        Assert.False(vm.DownloadNowCommand.CanExecute(null));
        _downloader.Gate.SetResult();
        await download;

        Assert.Equal(expected, vm.Status.Message);
        Assert.Equal(tone, vm.Status.Tone);
    }

    [Fact]
    public async Task DownloadNow_RunCannotFinish_SaysSo()
    {
        using var vm = Create(await SourcesAsync(Source("One")));
        _downloader.Error = new IOException("The disk is full.");

        await vm.DownloadNowCommand.ExecuteAsync(null);

        Assert.Equal("Could not finish the download. Check your free space and try again.", vm.Status.Message);
        Assert.True(vm.Status.IsError);
    }

    // The rows' names, or none while another thread is changing the list.
    private static string[] NamesOf(SourcesViewModel vm)
    {
        try
        {
            return vm.Items.Select(i => i.Name).ToArray();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return [];
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition was not reached.");
            await Task.Delay(10);
        }
    }

    private sealed class FakeDownloader : IDownloadWallpapers
    {
        // No test here runs the scheduled download
        public Task<DownloadOutcome> DownloadDueAsync() =>
            throw new NotSupportedException("The scheduled download is not part of this test.");

        public DownloadOutcome Outcome { get; set; } = new(1, 0);
        public TaskCompletionSource? Gate { get; set; }
        public Exception? Error { get; set; }

        public event Action? WallpapersDownloaded { add { } remove { } }

        public async Task<DownloadOutcome> DownloadAllAsync()
        {
            if (Gate is not null)
                await Gate.Task;
            if (Error is not null)
                throw Error;
            return Outcome;
        }
    }

    // The real sources for reading, with every write failing.
    private sealed class FailingWrites : IWallpaperSources
    {
        private readonly IWallpaperSources _inner;

        public FailingWrites(IWallpaperSources inner) => _inner = inner;

        public event Action? Changed { add { } remove { } }

        public Task<IReadOnlyList<ListedSource>> ListAsync() => _inner.ListAsync();

        public Task<SourceProblem?> AddAsync(SourceFields fields) => Task.FromException<SourceProblem?>(new IOException("The disk is full."));

        public Task<SourceProblem?> ReplaceAsync(SourceKey key, SourceFields fields) => Task.FromException<SourceProblem?>(new IOException("The disk is full."));

        public Task DeleteAsync(SourceKey key) => Task.FromException(new IOException("The disk is full."));

        public Task SetEnabledAsync(SourceKey key, bool isEnabled) => Task.FromException(new IOException("The disk is full."));

        public Task<SourceTestOutcome> TestAsync(SourceFields fields, CancellationToken cancellationToken) => _inner.TestAsync(fields, cancellationToken);
    }
}
