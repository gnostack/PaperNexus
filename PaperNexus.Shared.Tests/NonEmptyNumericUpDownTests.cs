using Avalonia.Controls;
using PaperNexus.Views;
using Xunit;

namespace PaperNexus.Tests;

// The number box both settings screens use (issue #262). An emptied box keeps the number it
// had, so the settings group bound to it never receives an empty box and saves nothing while
// the box is empty. Leaving the box then shows that number again: the NumericUpDown puts the
// text back from its value when it loses focus, which needs a window and is verified on screen.
//
// The screens' bindings are not built here: an Avalonia binding delivers its values on the
// first thread that created an Avalonia object in the process, which a test cannot choose.
// What a binding would carry is a change of the box's value, so the tests watch for one.
public class NonEmptyNumericUpDownTests
{
    // What typing does: the NumericUpDown sets its value from the text (an emptied box gives
    // no value) as the current value, which keeps the screen's binding in place.
    private static void Type(NumericUpDown box, decimal? value) => box.SetCurrentValue(NumericUpDown.ValueProperty, value);

    // The values the box sends on: every change of its value, as its binding would see them.
    private static List<decimal?> Sent(NumericUpDown box)
    {
        var sent = new List<decimal?>();
        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == NumericUpDown.ValueProperty)
                sent.Add((decimal?)e.NewValue);
        };
        return sent;
    }

    [Fact]
    public void Box_Emptied_KeepsItsNumber()
    {
        var box = new NonEmptyNumericUpDown { Minimum = 1, Maximum = 3650, Value = 40 };

        Type(box, null);

        Assert.Equal(40m, box.Value);
    }

    [Fact]
    public void Box_Emptied_SendsNothing()
    {
        var box = new NonEmptyNumericUpDown { Minimum = 1, Maximum = 3650, Value = 40 };
        var sent = Sent(box);

        Type(box, null);

        Assert.Empty(sent);
    }

    [Fact]
    public void Box_ANumberTypedAfterEmptying_IsSent()
    {
        var box = new NonEmptyNumericUpDown { Minimum = 1, Maximum = 3650, Value = 40 };
        var sent = Sent(box);

        Type(box, null);
        Type(box, 3);
        Type(box, 30);

        Assert.Equal(new decimal?[] { 3, 30 }, sent);
        Assert.Equal(30m, box.Value);
    }

    // Before the screen's binding gives the box its number there is nothing to keep.
    [Fact]
    public void Box_WithNoNumberYet_StaysWithout()
    {
        var box = new NonEmptyNumericUpDown();

        Type(box, null);

        Assert.Null(box.Value);
    }

    // Styled and themed as a NumericUpDown, so both screens' NumericUpDown styles reach it.
    [Fact]
    public void Box_IsStyledAsANumericUpDown()
    {
        var box = new NonEmptyNumericUpDown();

        Assert.Equal(typeof(NumericUpDown), box.StyleKey);
    }
}
