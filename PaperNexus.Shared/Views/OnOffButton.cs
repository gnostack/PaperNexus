using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace PaperNexus.Views;

// A button for something that is on or off, such as the heart and the ban: it looks and is
// styled like any other button, and also tells a screen reader whether it is on ("Favorite,
// toggle button, pressed"; issue #272). Bind IsChecked one way to what is saved, and give it a
// tooltip whose words never change, because the state is said beside them.
public class OnOffButton : ToggleButton
{
    // Takes Button's theme and every "Button" style. ToggleButton's own theme fills the button
    // with the accent color while it is on.
    protected override Type StyleKeyOverride => typeof(Button);

    // A press only runs the command. ToggleButton would turn itself over before the command
    // runs, and then say "on" for a change that failed or was refused; the state here changes
    // only when the saved one does.
    protected override void Toggle()
    {
    }
}
