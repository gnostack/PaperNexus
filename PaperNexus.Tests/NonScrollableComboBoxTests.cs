using System.Collections;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using PaperNexus.ViewModels;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// What a drop-down list hands a screen reader (issue #288). A closed list lists its choice among
// its children, because Avalonia's Linux accessibility can only name a chosen item it has already
// listed. What Orca says on a running window is in docs/platform-support.md.
public class NonScrollableComboBoxTests
{
    private static NonScrollableComboBox ListOf(IEnumerable options, int chosen)
    {
        var list = new NonScrollableComboBox();
        list.ItemsSource = options;
        list.SelectedIndex = chosen;
        return list;
    }

    // The names a screen reader reads from the closed list's children.
    private static List<string> Heard(NonScrollableComboBox list)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        return peer.GetChildren().Select(child => child.GetName()).ToList();
    }

    [Fact]
    public void AClosedList_ListsItsChoice()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, 0);

        Assert.Equal(["Alphabetical"], Heard(list));
    }

    [Fact]
    public void AfterAChange_TheNewChoiceIsListed()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, 0);
        var before = Heard(list);

        list.SelectedIndex = 1;

        Assert.Equal(["Alphabetical"], before);
        Assert.Equal(["Random"], Heard(list));
    }

    // A client that keeps the children it read is told to read them again.
    [Fact]
    public void AChange_ToldAfterTheChildrenAreRenewed()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, -1);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        var told = new List<string>();
        peer.GetChildren();
        peer.ChildrenChanged += (_, _) => told.Add("children");
        peer.PropertyChanged += (_, _) => told.Add("choice");

        list.SelectedIndex = 1;

        Assert.Equal(["children", "choice"], told);
    }

    [Fact]
    public void NoChoice_ListsNothing()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, 0);
        var before = Heard(list);

        list.SelectedIndex = -1;

        Assert.Single(before);
        Assert.Empty(Heard(list));
    }

    // The chosen item listed is the one Avalonia reports as selected: it answers a screen reader
    // only when the two are the same object.
    [Fact]
    public void TheListedChoice_IsTheOneReportedAsSelected()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, 1);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        var selected = peer.GetProvider<ISelectionProvider>()!.GetSelection();

        Assert.Same(Assert.Single(selected), Assert.Single(peer.GetChildren()));
    }

    // The list and its chosen item both say the choice's place in the whole list, never "1 of 1"
    // for the one item a closed list holds.
    [Theory]
    [InlineData(0, 4)]
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    [InlineData(0, 1)]
    [InlineData(799, 800)]
    public void TheChoicesPlace_IsItsPlaceInTheWholeList(int chosen, int count)
    {
        var list = ListOf(Enumerable.Range(1, count).Select(i => $"Font {i}").ToList(), chosen);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        var item = Assert.Single(peer.GetChildren());

        Assert.Equal((chosen + 1, count), (peer.GetPositionInSet(), peer.GetSizeOfSet()));
        Assert.Equal((chosen + 1, count), (item.GetPositionInSet(), item.GetSizeOfSet()));
    }

    [Fact]
    public void AfterAChange_ThePlaceAndTheNameFollow()
    {
        var list = ListOf(new[] { "Alphabetical", "Oldest first", "Random" }, 0);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        var item = Assert.Single(peer.GetChildren());
        var names = new List<object?>();
        item.PropertyChanged += (_, e) => names.Add(e.NewValue);

        list.SelectedIndex = 1;
        list.SelectedIndex = 2;

        Assert.Same(item, Assert.Single(peer.GetChildren()));
        Assert.Equal(["Oldest first", "Random"], names);
        Assert.Equal((3, 3), (item.GetPositionInSet(), item.GetSizeOfSet()));
        Assert.Equal((3, 3), (peer.GetPositionInSet(), peer.GetSizeOfSet()));
    }

    // Avalonia's -1 is "no position", which a screen reader leaves unsaid.
    [Fact]
    public void NoChoice_HasNoPlace()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, -1);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);

        Assert.Equal((-1, -1), (peer.GetPositionInSet(), peer.GetSizeOfSet()));
    }

    // Windows screen readers take the choice from here.
    [Fact]
    public void TheListsValue_IsStillTheChoice()
    {
        var list = ListOf(new[] { "Alphabetical", "Random" }, 1);
        var peer = ControlAutomationPeer.CreatePeerForElement(list);
        var value = peer.GetProvider<IValueProvider>()!;

        Assert.Equal("Random", value.Value);
        list.SelectedIndex = -1;
        Assert.Null(value.Value);
    }

    // The settings window's options are view model records, which a list shows by their label: a
    // screen reader must hear that label and never the record's type name.
    [Fact]
    public void EverySettingsOption_IsHeardByItsLabel()
    {
        var options = new List<(string Label, object Option)>();
        options.AddRange(DownloadSettingsViewModel.ResolutionOptions.Select(o => (o.Label, (object)o)));
        options.AddRange(SlideshowSettingsViewModel.ScheduleModeOptions.Select(o => (o.Label, (object)o)));
        options.AddRange(SlideshowSettingsViewModel.IntervalTypeOptions.Select(o => (o.Label, (object)o)));
        options.AddRange(SlideshowSettingsViewModel.SlideshowOrderOptions.Select(o => (o.Label, (object)o)));
        options.AddRange(SlideshowSettingsViewModel.AllFillStyleOptions.Select(o => (o.Label, (object)o)));
        options.AddRange(AnnotationSettingsViewModel.AnnotationPositionOptions.Select(o => (o.Label, (object)o)));

        var list = ListOf(options.Select(o => o.Option).ToList(), 0);
        var heard = new List<string>();
        for (var i = 0; i < options.Count; i++)
        {
            list.SelectedIndex = i;
            heard.AddRange(Heard(list));
        }

        Assert.Equal(options.Select(o => o.Label), heard);
    }

    // The source dialog's Type list writes its options as items rather than view model options.
    [Fact]
    public void AnItemWrittenInMarkup_IsHeardByItsWords()
    {
        var list = new NonScrollableComboBox();
        list.Items.Add(new ComboBoxItem { Content = "HTTP JSON", Tag = "HttpJson" });
        list.SelectedIndex = 0;

        Assert.Equal(["HTTP JSON"], Heard(list));
    }
}
