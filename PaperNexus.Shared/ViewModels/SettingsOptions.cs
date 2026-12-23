namespace PaperNexus.ViewModels;

// The choices the settings pickers list. Each keeps its label for ToString, so a picker shows
// the label, and its description for the line under the picker.

public record ResolutionOption(string Label, string Description, int Width, int Height)
{
    public override string ToString() => Label;
}

public record FillStyleOption(string Label, string Description, WallpaperFillStyle Style)
{
    public override string ToString() => Label;
}

public record SlideshowOrderOption(string Label, string Description, SlideshowOrder Order)
{
    public override string ToString() => Label;
}

public record AnnotationPositionOption(string Label, string Description, AnnotationPosition Position)
{
    public override string ToString() => Label;
}

public record ScheduleModeOption(string Label, SlideshowScheduleMode Mode)
{
    public override string ToString() => Label;
}

// FixedValues, when set, are the only numbers the unit allows, picked from a list instead of typed
// (IntervalRule).
public record IntervalTypeOption(string Label, IntervalType Type, double Minimum, double Maximum, IReadOnlyList<int>? FixedValues = null)
{
    public bool HasFixedValues => FixedValues is { Count: > 0 };

    public override string ToString() => Label;
}

// What a settings group reports for the screen's status line: what happened, its tone, when the
// action that led to it started, and how long it stays (milliseconds; a failure stays until the
// person acts, StatusLine). No text means an action that worked and shows its result elsewhere.
public sealed record SettingsStatus(string? Text, StatusTone Tone, ActionStart Started, int DurationMs = StatusLine.DurationMs)
{
    public static SettingsStatus Failure(string text) => new(text, StatusTone.Error, ActionStart.Now());

    public static SettingsStatus Worked(ActionStart started) => new(null, StatusTone.Success, started);
}

// A yes-or-no question a settings group needs answered before it acts: the window's title (the
// desktop's dialog title) and the question.
public sealed record SettingsQuestion(string Title, string Message);
