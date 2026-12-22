using System.Globalization;

namespace PaperNexus.ViewModels;

// What a person typed into a search box, and whether a row matches it: every typed word must be
// somewhere in the words searched, in any order, ignoring capitals and accents, so "hamnoy aurora"
// finds "Aurora borealis over Hamnøy in Norway".
public sealed class SearchWords
{
    // The comparison is the invariant culture's on every device: in a Turkish or Norwegian one
    // "i" would not match "I", or "o" would not match "ø" (measured).
    private static readonly CompareInfo Comparison = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions Ignoring = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static readonly SearchWords None = new(string.Empty);

    private readonly string[] _words;

    public SearchWords(string? typed)
    {
        Text = typed?.Trim() ?? string.Empty;
        _words = Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    // What was typed, without the spaces around it.
    public string Text { get; }

    // Nothing was typed, so every row matches.
    public bool IsEmpty => _words.Length == 0;

    // Whether each typed word is in at least one of the texts.
    public bool Match(IReadOnlyList<string> texts)
    {
        foreach (var word in _words)
        {
            var found = texts.Any(text => Comparison.IndexOf(text ?? string.Empty, word, Ignoring) >= 0);
            if (!found)
                return false;
        }
        return true;
    }

    // Whether both look for the same words in the same order.
    public bool IsSameSearch(SearchWords other)
    {
        other.ThrowIfNull();
        return _words.SequenceEqual(other._words, StringComparer.Ordinal);
    }
}
