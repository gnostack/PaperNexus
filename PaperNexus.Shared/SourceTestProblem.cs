using System.Net;

namespace PaperNexus;

// Why a source's feed could not be read by the source form's Test.
public enum SourceTestProblem
{
    // No connection, no such website, or no answer in time.
    WebsiteNotReached,
    WebsiteAnsweredWithError,
    FeedNotJson,
    ImageUrlJPathNotValid,
    TitleJPathNotValid,

    // Anything else, such as a JPath that finds something other than text.
    FeedNotRead,
}

// Tells the problems apart from what IWallpaperSources.TestAsync threw.
public static class SourceTestProblems
{
    // The caller has already set aside a test the person cancelled, so a cancellation here is
    // the feed reader's time running out.
    public static SourceTestProblem From(Exception error, SourceFields fields)
    {
        error.ThrowIfNull();
        fields.ThrowIfNull();
        switch (error)
        {
            case HttpRequestException { StatusCode: not null }:
                return SourceTestProblem.WebsiteAnsweredWithError;
            // WebException is what Android's own HTTP handler throws for a website it cannot reach
            case HttpRequestException or IOException or WebException or OperationCanceledException:
                return SourceTestProblem.WebsiteNotReached;
            case JsonException { InnerException: JsonReaderException }:
                return SourceTestProblem.FeedNotJson;
            case JsonException:
                return JPathProblem(fields);
            default:
                return SourceTestProblem.FeedNotRead;
        }
    }

    // Which of the two JPaths cannot be read, in the order the form shows them.
    private static SourceTestProblem JPathProblem(SourceFields fields)
    {
        if (!HttpWallpaperSourceService.IsValidJPath(fields.ImageUrlJPath.Trim()))
            return SourceTestProblem.ImageUrlJPathNotValid;
        if (!HttpWallpaperSourceService.IsValidJPath(fields.TitleJPath.Trim()))
            return SourceTestProblem.TitleJPathNotValid;
        return SourceTestProblem.FeedNotRead;
    }
}
