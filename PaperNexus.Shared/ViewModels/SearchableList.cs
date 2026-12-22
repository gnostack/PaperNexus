using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PaperNexus.ViewModels;

// A list a person can search, on either device (issue #251): what they typed, and what to say when
// nothing matches. SearchBox shows this part; SearchableList<T> adds the rows.
//
// The search is applied once typing pauses; emptying the box applies at once. The text belongs to
// the view model that owns the list, so it lasts as long as that does: across tabs on both
// devices, and across a recreated screen on the phone, until the desktop's window closes or the
// app ends. It is never saved.
public abstract partial class SearchableList : ObservableObject, IDisposable
{
    // How long typing must pause before the search is applied.
    internal const int TypingPauseMs = 250;

    private readonly string _rowsName;
    private readonly object _pauseLock = new();
    private CancellationTokenSource _pauseCts = new();

    // What is typed in the box now.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText))]
    private string _searchText = string.Empty;

    protected SearchableList(string searchLabel, string rowsName)
    {
        SearchLabel = searchLabel.ThrowIfNull();
        _rowsName = rowsName.ThrowIfNull();
    }

    // The box's name, shown in it while it is empty: "Search gallery".
    public string SearchLabel { get; }

    public bool HasSearchText => !string.IsNullOrEmpty(SearchText);

    // The search the list shows now.
    protected SearchWords Applied { get; private set; } = SearchWords.None;

    // The list has rows, but none matches the search. An empty list is not "no matches".
    public abstract bool HasNoMatches { get; }

    public string NoMatchesText => $"No {_rowsName} match \"{Applied.Text}\".";

    // Raised after the list shows another search's rows, so the view starts it at its top.
    public event Action? SearchApplied;

    // Empties the box and shows every row at once.
    public void ClearSearch() => SearchText = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        var words = new SearchWords(value);
        CancellationTokenSource cts;
        lock (_pauseLock)
        {
            _pauseCts.Cancel();
            _pauseCts.Dispose();
            cts = new CancellationTokenSource();
            _pauseCts = cts;
        }

        if (words.IsEmpty)
            Apply(words);
        else
            _ = ApplyAfterPauseAsync(words, cts.Token);
    }

    private async Task ApplyAfterPauseAsync(SearchWords words, CancellationToken token)
    {
        try
        {
            await Task.Delay(TypingPauseMs, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        Apply(words);
    }

    // The same words typed again (a space added, a letter typed and taken back) change nothing,
    // so the list keeps its place.
    private void Apply(SearchWords words)
    {
        if (words.IsSameSearch(Applied))
            return;
        Applied = words;
        ShowMatches();
        SearchApplied?.Invoke();
    }

    // Shows exactly the rows that match the applied search.
    protected abstract void ShowMatches();

    // Drops a search still waiting for the pause; the owner is going away.
    public void Dispose()
    {
        lock (_pauseLock)
            _pauseCts.Cancel();
    }
}

// A searchable list's rows: All holds every row, and Shown the ones that match, in the same order;
// the screen shows Shown. A row keeps its object whether or not it is shown, so what is done to a
// shown row is done to that row, and a change to a hidden one is there when the search is cleared.
public sealed class SearchableList<T> : SearchableList
    where T : class
{
    private readonly Func<T, IReadOnlyList<string>> _searchedTexts;
    private readonly ObservableCollection<T> _all = [];
    private readonly ObservableCollection<T> _shown = [];

    // searchedTexts gives the texts of a row a search looks in.
    public SearchableList(string searchLabel, string rowsName, Func<T, IReadOnlyList<string>> searchedTexts)
        : base(searchLabel, rowsName)
    {
        _searchedTexts = searchedTexts.ThrowIfNull();
        Shown = new ReadOnlyObservableCollection<T>(_shown);
    }

    public IReadOnlyList<T> All => _all;

    public ReadOnlyObservableCollection<T> Shown { get; }

    public override bool HasNoMatches => _all.Count > 0 && _shown.Count == 0;

    // The only way to add, move, remove or refresh rows: change is given every row, and the rows
    // that then match are shown once it is done, whatever happened on the way.
    public void Change(Action<ObservableCollection<T>> change)
    {
        change.ThrowIfNull();
        try
        {
            change(_all);
        }
        finally
        {
            ShowMatches();
        }
    }

    // Brings Shown to the matching rows with the fewest changes, so a row that stays keeps its
    // place on the screen, its loaded picture and the desktop's selection.
    protected override void ShowMatches()
    {
        var matching = Applied.IsEmpty ? [.. _all] : _all.Where(row => Applied.Match(_searchedTexts(row))).ToList();
        var keep = new HashSet<T>(matching, ReferenceEqualityComparer.Instance);
        for (var index = _shown.Count - 1; index >= 0; index--)
        {
            if (!keep.Contains(_shown[index]))
                _shown.RemoveAt(index);
        }

        var shown = new HashSet<T>(_shown, ReferenceEqualityComparer.Instance);
        for (var index = 0; index < matching.Count; index++)
        {
            var row = matching[index];
            if (index < _shown.Count && ReferenceEquals(_shown[index], row))
                continue;
            if (shown.Contains(row))
                _shown.Move(_shown.IndexOf(row), index);
            else
                _shown.Insert(index, row);
        }

        OnPropertyChanged(nameof(HasNoMatches));
        OnPropertyChanged(nameof(NoMatchesText));
    }
}

// The three lists both apps search: what each box is called and what a search in it looks at. A
// picture is found by the title on its card, never by its file name, whose end is a code no one
// sees; a source by its name and its web address.
public static class SearchableLists
{
    public static SearchableList<GalleryItem> Gallery() =>
        new("Search gallery", "wallpapers", picture => [picture.DisplayName]);

    public static SearchableList<GalleryItem> Favorites() =>
        new("Search favorites", "favorites", picture => [picture.DisplayName]);

    public static SearchableList<SourceItem> Sources() =>
        new("Search sources", "sources", source => [source.Name, source.Url]);
}
