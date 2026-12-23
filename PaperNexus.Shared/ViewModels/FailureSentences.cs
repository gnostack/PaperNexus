namespace PaperNexus.ViewModels;

// What a person reads when something they asked for failed, on either device. Every sentence
// shown for an exception is written here and nowhere else, so changing its words is one edit.
//
// Each says what did not happen, then what to do: "Could not save the source. Check your free
// space and try again." An exception's own message never reaches a screen. It is written for
// developers, it can hold a file path, and the phone's Release build has only the messages'
// names in it ("UnauthorizedAccess_IODenied_Path", docs/android.md, "Failure messages"). The
// exception goes to the log, where the caller writes it (issue #276).
//
// A sentence must be true for every failure that can reach it. An action that can half succeed
// has a sentence for each half.
public static class FailureSentences
{
    // The end of every sentence for a save: free space is what a person can put right.
    private const string CheckSpace = " Check your free space and try again.";

    // --- Settings and sources ---

    public const string SettingsNotSaved = "Could not save your settings." + CheckSpace;
    public const string SourceNotSaved = "Could not save the source." + CheckSpace;
    public const string SourceNotDeleted = "Could not delete the source." + CheckSpace;

    // The run itself stopped: before its first picture (the folder cannot be made), or after the
    // last (its times cannot be saved), so it claims nothing about the pictures. A source that
    // failed is not an exception; DownloadSentence words those.
    public const string DownloadNotFinished = "Could not finish the download." + CheckSpace;

    // A source's switch that could not be saved.
    public static string SourceNotSwitched(bool turningOn) =>
        (turningOn ? "Could not turn the source on." : "Could not turn the source off.") + CheckSpace;

    // --- The device ---

    public const string BrowserNotOpened = "Could not open the browser. Check that one is installed.";
    public const string FolderNotOpened = "Could not open the folder. Check that it still exists.";

    // The restart can fail after the data is gone, so it does not say nothing was reset.
    public const string FactoryResetNotFinished = "Could not finish the factory reset. Close PaperNexus and open it again.";

    // The box and its setting keep the person's choice when this fails; only what happens at
    // sign-in did not change.
    public static string StartupNotChanged(bool turningOn) => turningOn
        ? "Could not set PaperNexus to start when you sign in. Try again."
        : "Could not stop PaperNexus from starting when you sign in. Try again.";

    // --- The source form's Test ---

    public const string WebsiteNotReached = "Could not reach the website. Check the URL and your connection.";
    public const string WebsiteAnsweredWithError = "The website answered with an error. Check the URL or try again later.";
    public const string FeedNotJson = "The URL did not return a JSON feed. Check the URL.";
    public const string ImageUrlJPathNotValid = "Image URL JPath is not valid. Check it and test again.";
    public const string TitleJPathNotValid = "Title JPath is not valid. Check it and test again.";
    public const string FeedNotRead = "Could not read the feed. Check the URL and both JPaths.";

    // The sentence for a test problem.
    public static string SourceTestFailed(SourceTestProblem problem) => problem switch
    {
        SourceTestProblem.WebsiteNotReached => WebsiteNotReached,
        SourceTestProblem.WebsiteAnsweredWithError => WebsiteAnsweredWithError,
        SourceTestProblem.FeedNotJson => FeedNotJson,
        SourceTestProblem.ImageUrlJPathNotValid => ImageUrlJPathNotValid,
        SourceTestProblem.TitleJPathNotValid => TitleJPathNotValid,
        _ => FeedNotRead,
    };
}
