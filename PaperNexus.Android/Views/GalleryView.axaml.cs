using Avalonia.Controls;

namespace PaperNexus.Views;

// The Gallery tab's cards. Its view model is set by MainView, which also tells it when the tab
// is first shown. The thumbnails of its cards are held only while the tab is on the screen,
// and its scroll place is kept in the view model across recreated screens.
public partial class GalleryView : UserControl
{
    private readonly ListPlace _place;

    public GalleryView()
    {
        InitializeComponent();
        _ = new CardThumbnails(Cards);
        _place = new ListPlace(this, Scroller);
        // The search box is always on the screen, so a tap never scrolls the list
        _ = new KeyboardLift(this, Layout, Scroller, tapsScrollTheList: false);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _place.Restore();
    }
}
