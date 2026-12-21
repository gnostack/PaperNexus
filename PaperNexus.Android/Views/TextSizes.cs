using Android.Util;

namespace PaperNexus.Views;

// The app's text follows the phone's font size setting (issue #234). Avalonia 12.2.2 on Android
// reads only the screen density, never the font size, so the app converts its own text sizes.
// Each size is written here in sp, the size at the phone's default font size, and stored as an
// application resource in Avalonia's units; the views and the Fluent theme read them with
// DynamicResource. MainActivity applies them each time Android creates the activity, which it
// does after every font size change.
//
// The conversion is Android's own (TypedValue.ApplyDimension with sp): since Android 14 the font
// scale is no longer a plain multiplier (large text grows less than small text), and Android's
// documentation for Configuration.fontScale says to convert sizes this way. The result is in
// pixels; Avalonia's units are pixels divided by the screen density.
internal static class TextSizes
{
    private static readonly (string Key, float Sp)[] Sizes =
    [
        // The phone's views (PaperNexus.Android/Views)
        ("HintFontSize", 13),
        ("LabelFontSize", 14),
        ("BodyFontSize", 16),
        ("HeadingFontSize", 18),
        ("PageTitleFontSize", 20),
        ("SecretMarkFontSize", 22),
        // The Fluent theme's: what every text without a size of its own inherits (buttons, text
        // boxes, switches), and the labels under the bottom tabs' icons
        ("ControlContentThemeFontSize", 14),
        ("TabbedPageTabItemHeaderFontSize", 12),
        // The easter egg overlay's (PaperNexus.Shared/Views/EasterEggOverlay.axaml); the desktop
        // App defines the same two at these sizes
        ("EasterEggMessageFontSize", 16),
        ("EasterEggDismissHintFontSize", 10),
    ];

    // Writes every size, converted at the phone's current font size, into the app's resources.
    public static void Apply(Android.Content.Res.Resources resources)
    {
        var metrics = resources.DisplayMetrics;
        var application = Avalonia.Application.Current;
        if (metrics is null || application is null)
            return;
        foreach (var (key, sp) in Sizes)
        {
            var pixels = TypedValue.ApplyDimension(ComplexUnitType.Sp, sp, metrics);
            double size = pixels / metrics.Density;
            application.Resources[key] = size;
        }
    }
}
