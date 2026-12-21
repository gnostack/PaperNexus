using Avalonia.Controls;

namespace PaperNexus.Views;

// A number box that always holds a number (issue #262). Avalonia's NumericUpDown treats an
// emptied box as no value and passes that on to the view model; this one keeps the number it
// had instead, so nothing is saved while the box is empty. When the box is left empty, the
// NumericUpDown writes its value back into the text, so the box shows the last saved number
// again, as it does after a fraction that does not parse. The up and down buttons on an empty
// box step from that number.
public class NonEmptyNumericUpDown : NumericUpDown
{
    // Styled, and themed, as a NumericUpDown.
    protected override Type StyleKeyOverride => typeof(NumericUpDown);

    // An empty box (no value) keeps the current value.
    protected override decimal? OnCoerceValue(decimal? baseValue)
    {
        var value = baseValue ?? Value;
        return base.OnCoerceValue(value);
    }
}
