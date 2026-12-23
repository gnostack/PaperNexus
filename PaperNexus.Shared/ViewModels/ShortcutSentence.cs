namespace PaperNexus.ViewModels;

// What a tap on the phone's long-press menu ("Next Wallpaper", "Random Wallpaper") shows in its
// pop-up, from what the change came to (issue #203, step 6). A change that worked shows nothing:
// the new wallpaper is the answer. A tap while a change was running shows nothing either, and
// with no pictures the app opens instead. The failures' words are in FailureSentences.
public static class ShortcutSentence
{
    // The pop-up's sentence, or null when the tap shows none.
    public static string? For(ShortcutChangeOutcome outcome)
    {
        var sentence = outcome switch
        {
            ShortcutChangeOutcome.Failed => FailureSentences.WallpaperNotChangedPopUp,
            ShortcutChangeOutcome.ChangedNotSaved => FailureSentences.WallpaperChangedNotSavedPopUp,
            ShortcutChangeOutcome.NotAllowed => CurrentWallpaperViewModel.NotAllowedText,
            _ => null,
        };
        return sentence;
    }
}
