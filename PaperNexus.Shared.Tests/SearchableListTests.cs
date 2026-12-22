using System.Collections.Specialized;
using System.Globalization;
using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// The searchable list both apps' Gallery, Favorites and Sources lists are built on (issue #251):
// what matches, when a search is applied, and what a change to the rows shows during a search.
public class SearchableListTests
{
    private sealed class Row(string name, string address = "")
    {
        public string Name { get; set; } = name;

        public string Address { get; } = address;
    }

    private static SearchableList<Row> Create(params Row[] rows)
    {
        var list = new SearchableList<Row>("Search things", "things", row => [row.Name, row.Address]);
        list.Change(all =>
        {
            foreach (var row in rows)
                all.Add(row);
        });
        return list;
    }

    private static string[] Names(SearchableList<Row> list) => list.Shown.Select(row => row.Name).ToArray();

    // Types a search and waits until the list shows it.
    private static async Task SearchAsync(SearchableList list, string text)
    {
        var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnApplied() => applied.TrySetResult();
        list.SearchApplied += OnApplied;
        list.SearchText = text;
        await applied.Task.WaitAsync(TimeSpan.FromSeconds(5));
        list.SearchApplied -= OnApplied;
    }

    [Theory]
    [InlineData("norway", true)]
    [InlineData("NORWAY", true)]
    [InlineData("aurora norway", true)]
    [InlineData("norway aurora", true)]
    [InlineData("  norway   aur ", true)]
    [InlineData("hamnoy", true)]
    [InlineData("Hamnøy", true)]
    [InlineData("aurora sweden", false)]
    [InlineData("auroranorway", false)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData(null, true)]
    public void Match_EveryWord_AnyOrder_IgnoringCapitalsAndAccents(string? typed, bool expected)
    {
        var words = new SearchWords(typed);

        Assert.Equal(expected, words.Match(["Aurora borealis over Hamnøy in Norway"]));
    }

    [Theory]
    [InlineData("turkiye", "Temple of Apollo in Side, Antalya, Türkiye")]
    [InlineData("cote", "Nice, Provence-Alpes-Côte d'Azur, France")]
    [InlineData("galapagos", "Isabela Island, Galápagos Islands, Ecuador")]
    [InlineData("krün", "Morning mist over Krun valley")]
    [InlineData("island", "ISLAND")]
    public void Match_IsTheSameInEveryCulture(string typed, string text)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { "en-US", "tr-TR", "nb-NO", "de-DE" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                Assert.True(new SearchWords(typed).Match([text]), culture);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    // The words may be spread over the texts searched: one in the name, one in the address.
    [Fact]
    public void Match_AWordInEachText()
    {
        var words = new SearchWords("daily peapix");

        Assert.True(words.Match(["Bing Daily 4k", "https://peapix.com/bing/feed"]));
        Assert.False(words.Match(["Bing Daily 4k", "https://other.test/feed"]));
    }

    // A picture is found by its title and not by the code at the end of its file name; a source by
    // its name and address and not by its schedule.
    [Fact]
    public async Task TheAppsLists_SearchTheTitle_AndTheNameAndAddress()
    {
        using var gallery = SearchableLists.Gallery();
        gallery.Change(all => all.Add(new GalleryItem("/p/Lake - decade.jpg", false, false, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask)));
        await SearchAsync(gallery, "lake");
        Assert.Single(gallery.Shown);
        await SearchAsync(gallery, "dec");
        Assert.Empty(gallery.Shown);

        using var sources = SearchableLists.Sources();
        var fields = new SourceFields("Bing", "https://peapix.test/feed", "$[*].imageUrl", "$[*].title", "0 */8 * * *", true);
        sources.Change(all => all.Add(new SourceItem(new ListedSource(new SourceKey("Bing", 0), fields), _ => { }, _ => Task.CompletedTask, (_, _) => Task.CompletedTask)));
        await SearchAsync(sources, "peapix");
        Assert.Single(sources.Shown);
        await SearchAsync(sources, "*/8");
        Assert.Empty(sources.Shown);
    }

    [Fact]
    public async Task ASearch_ShowsTheMatches_InTheListsOrder_AndClearingShowsAll()
    {
        using var list = Create(new Row("b lake"), new Row("sea"), new Row("a lake"));

        await SearchAsync(list, "lake");
        Assert.Equal(["b lake", "a lake"], Names(list));
        Assert.True(list.HasSearchText);
        Assert.Equal(3, list.All.Count);

        list.ClearSearch();
        Assert.Equal(["b lake", "sea", "a lake"], Names(list));
        Assert.False(list.HasSearchText);
        Assert.Equal(string.Empty, list.SearchText);
    }

    // Only the last of several quick keys is searched, once the typing pauses.
    [Fact]
    public async Task Typing_IsSearchedOnce_WhenItPauses()
    {
        using var list = Create(new Row("lake"), new Row("sea"));
        var applied = 0;
        list.SearchApplied += () => applied++;

        list.SearchText = "s";
        list.SearchText = "se";
        list.SearchText = "sea";
        Assert.Equal(2, list.Shown.Count);
        Assert.Equal(0, applied);

        await TestHelpers.WaitUntilAsync(() => Task.FromResult(list.Shown.Count == 1));
        Assert.Equal(["sea"], Names(list));
        Assert.Equal(1, applied);
    }

    // The list keeps its place when the words did not change.
    [Fact]
    public async Task ASpaceAfterTheWords_IsNotANewSearch()
    {
        using var list = Create(new Row("lake"), new Row("sea"));
        await SearchAsync(list, "lake");
        var applied = 0;
        list.SearchApplied += () => applied++;

        list.SearchText = "lake ";
        await Task.Delay(SearchableList.TypingPauseMs * 2);

        Assert.Equal(0, applied);
        Assert.Equal(["lake"], Names(list));
    }

    [Fact]
    public async Task ClearingDuringThePause_DropsTheSearch()
    {
        using var list = Create(new Row("lake"), new Row("sea"));

        list.SearchText = "lake";
        list.ClearSearch();
        await Task.Delay(SearchableList.TypingPauseMs * 2);

        Assert.Equal(2, list.Shown.Count);
    }

    [Fact]
    public async Task Dispose_DropsAWaitingSearch()
    {
        var list = Create(new Row("lake"), new Row("sea"));

        list.SearchText = "lake";
        list.Dispose();
        await Task.Delay(SearchableList.TypingPauseMs * 2);

        Assert.Equal(2, list.Shown.Count);
    }

    [Fact]
    public async Task NoMatches_SaysWhatWasSearched_ButAnEmptyListDoesNot()
    {
        using var list = Create(new Row("lake"));
        Assert.False(list.HasNoMatches);

        await SearchAsync(list, " norway ");
        Assert.True(list.HasNoMatches);
        Assert.Equal("No things match \"norway\".", list.NoMatchesText);

        list.Change(all => all.Clear());
        Assert.False(list.HasNoMatches);
    }

    // Rows added, renamed, moved and removed during a search: the list always shows exactly what
    // matches, and clearing it shows everything that happened meanwhile.
    [Fact]
    public async Task ChangesDuringASearch_ShowOnlyWhatMatches()
    {
        var lake = new Row("lake");
        var sea = new Row("sea");
        using var list = Create(lake, sea);
        await SearchAsync(list, "lake");

        list.Change(all => all.Insert(0, new Row("new lake")));
        list.Change(all => all.Add(new Row("new sea")));
        Assert.Equal(["new lake", "lake"], Names(list));

        list.Change(_ => lake.Name = "pond");
        list.Change(_ => sea.Name = "sea lake");
        Assert.Equal(["new lake", "sea lake"], Names(list));

        list.Change(all => all.Move(0, 3));
        Assert.Equal(["sea lake", "new lake"], Names(list));

        list.Change(all => all.Remove(sea));
        Assert.Equal(["new lake"], Names(list));

        list.ClearSearch();
        Assert.Equal(["pond", "new sea", "new lake"], Names(list));
    }

    // A row that stays is never taken out and put back, so its card keeps its loaded picture.
    [Fact]
    public async Task ARowThatStays_IsNotRebuilt()
    {
        var lake = new Row("lake");
        using var list = Create(new Row("sea"), lake, new Row("hill"));
        var removed = new List<object>();
        ((INotifyCollectionChanged)list.Shown).CollectionChanged += (_, e) =>
        {
            Assert.NotEqual(NotifyCollectionChangedAction.Reset, e.Action);
            foreach (var row in e.OldItems ?? Array.Empty<object>())
                removed.Add(row);
        };

        await SearchAsync(list, "lake");
        list.ClearSearch();

        Assert.DoesNotContain(lake, removed);
        Assert.Equal(["sea", "lake", "hill"], Names(list));
    }

    // A change that fails half way still leaves the list showing what is there.
    [Fact]
    public void AChangeThatFails_StillShowsTheRows()
    {
        using var list = Create(new Row("lake"));

        Assert.Throws<InvalidOperationException>(() => list.Change(all =>
        {
            all.Add(new Row("sea"));
            throw new InvalidOperationException();
        }));

        Assert.Equal(["lake", "sea"], Names(list));
    }
}
