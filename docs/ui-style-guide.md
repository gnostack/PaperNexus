# PaperNexus UI Style Guide

Avalonia AXAML patterns used throughout `MainWindow.axaml`. Follow these when adding new UI sections.

---

## Colors

| Role | Value |
|---|---|
| Window background | `#2B2B2B` |
| Panel / group background | `#1E1E1E` |
| Gallery card background | `#222222` |
| Thumbnail placeholder | `#2A2A2A` |
| Separator line | `#333` |
| Border / outline | `#444` / `#555` |
| Favorite (active) | `#E06C75` |
| Ban (active) | `#F97316` |
| Destructive (delete) | `#E06C75` |
| Muted label | `Opacity="0.6"` |
| Description text | `Opacity="0.5"` |
| Group heading | `Opacity="0.85"` |

---

## Settings Group

Wrap each logical group in a `Border` with inner `StackPanel`:

```xml
<Border Background="#1E1E1E" BorderBrush="#444" BorderThickness="1" CornerRadius="6" Padding="12">
    <StackPanel Spacing="12">
        <TextBlock Text="Group Name" FontWeight="SemiBold" FontSize="13" Opacity="0.85"/>
        <!-- separators and controls -->
    </StackPanel>
</Border>
```

### Section Separator

```xml
<Border Height="1" Background="#333"/>
```

---

## Labeled Control

Order: **label → control → description**. Description always goes *beneath* the control.

```xml
<StackPanel Spacing="4">
    <TextBlock x:Name="MyLabel" Text="Label" FontSize="12" Opacity="0.6"/>
    <!-- control (TextBox, NumericUpDown, etc.), named by its label:
         AutomationProperties.LabeledBy="{Binding #MyLabel}" -->
    <TextBlock Text="Description of what this does."
               FontSize="11" Opacity="0.5" TextWrapping="Wrap"/>
</StackPanel>
```

### ComboBox with dynamic description

When options have distinct meanings, bind the description to the selected item's `Description` property so it updates with the selection. Add a `Description` property to the option record (keep `ToString()` returning just the label):

```csharp
public record MyOption(string Label, string Description, MyEnum Value)
{
    public override string ToString() => Label;
}
```

```xml
<StackPanel Spacing="4">
    <TextBlock x:Name="MyLabel" Text="Label" FontSize="12" Opacity="0.6"/>
    <v:NonScrollableComboBox ItemsSource="{x:Static vm:ViewModel.MyOptions}"
                             AutomationProperties.LabeledBy="{Binding #MyLabel}"
                             SelectedItem="{Binding SelectedOption}"
                             HorizontalAlignment="Stretch"/>
    <TextBlock Text="{Binding SelectedOption.Description}"
               FontSize="11" Opacity="0.5" TextWrapping="Wrap"/>
</StackPanel>
```

### ComboBox with computed description

When the description depends on more than just the selected item (e.g. a typed value, external state, or validation), bind the description TextBlock to a ViewModel property instead of the option's `Description` field. The ViewModel property reads the current selection and any dependent state to produce the string:

```csharp
public string MyDescription
{
    get
    {
        if (SelectedOption.Value == MyEnum.Special)
            return ComputeDescriptionFrom(SomeOtherProperty);
        return SelectedOption.Description;
    }
}
```

Notify it from any property that affects the output:

```csharp
set
{
    if (SetProperty(ref _selectedOption, value))
        OnPropertyChanged(nameof(MyDescription));
}
partial void OnSomeOtherPropertyChanged(string value) => OnPropertyChanged(nameof(MyDescription));
```

```xml
<TextBlock Text="{Binding MyDescription}" FontSize="11" Opacity="0.5" TextWrapping="Wrap"/>
```

### Number box

Every number a person types is a `NonEmptyNumericUpDown` (`PaperNexus.Shared/Views/`), never Avalonia's `NumericUpDown`, on both devices. An emptied box keeps its number: nothing is saved while it is empty, and once the box is left it shows the last saved number again, as it does after a fraction that does not parse. The up and down buttons on an empty box step from that number. It is styled as a `NumericUpDown`, so a `NumericUpDown` style selector reaches it. Bind it to a plain number (`int`, `double`) in the view model, never a nullable one: the view model never sees an empty box (issue #262).

```xml
<v:NonEmptyNumericUpDown Value="{Binding Download.RetentionDays}"
                         Minimum="1" Maximum="3650" Increment="30"
                         FormatString="0" ParsingNumberStyle="Integer"/>
```

### Label + Toggle (right-aligned checkbox)

For settings where a checkbox enables/disables the section:

```xml
<Grid ColumnDefinitions="*,Auto">
    <TextBlock Grid.Column="0" Text="Feature Name" FontSize="12" Opacity="0.6" VerticalAlignment="Center"/>
    <CheckBox Grid.Column="1" IsChecked="{Binding FeatureEnabled}"
              ToolTip.Tip="Describe what it does"/>
</Grid>
```

For a group-level enabled toggle in the heading row:

```xml
<Grid ColumnDefinitions="*,Auto">
    <TextBlock Grid.Column="0" Text="Group Name" FontWeight="SemiBold" FontSize="13" Opacity="0.85" VerticalAlignment="Center"/>
    <CheckBox Grid.Column="1" Content="Enabled" IsChecked="{Binding GroupEnabled}" VerticalAlignment="Center"/>
</Grid>
```

### Collapsing sub-panels when disabled

When a toggle controls whether a group of sub-settings is relevant, wrap the sub-settings in a `StackPanel` with `IsVisible` bound to the toggle property. This collapses them entirely rather than greying them out:

```xml
<!-- Group-level toggle in heading -->
<Grid ColumnDefinitions="*,Auto">
    <TextBlock Grid.Column="0" Text="Feature" FontWeight="SemiBold" FontSize="13" Opacity="0.85" VerticalAlignment="Center"/>
    <CheckBox Grid.Column="1" Content="Enabled" IsChecked="{Binding FeatureEnabled}" VerticalAlignment="Center"/>
</Grid>
<StackPanel Spacing="12" IsVisible="{Binding FeatureEnabled}">
    <!-- sub-settings here -->
</StackPanel>
```

For a checkbox that reveals additional options beneath it:

```xml
<StackPanel Spacing="4">
    <CheckBox Content="Feature Name" IsChecked="{Binding FeatureEnabled}"/>
    <StackPanel Spacing="4" IsVisible="{Binding FeatureEnabled}">
        <!-- dependent controls here -->
    </StackPanel>
</StackPanel>
```

Use `IsEnabled` only when the control should remain visible but inactive (e.g. a text field that shows its current value while disabled).

---

## Buttons

### Toolbar buttons (tab toolbars)

```xml
<Button Classes="icon" Command="{Binding ...}" ToolTip.Tip="..." Padding="8,4">
    <PathIcon Data="..." Width="12" Height="12"/>
</Button>
```

### Search box (tab toolbars)

Each list a person can search has a `SearchBox` (`PaperNexus.Shared/Views/`, shared with the phone)
in its tab's toolbar row, filling the width beside the toolbar's buttons. It is always on the
screen, also over an empty list. Its `DataContext` is the list's `SearchableList<T>`, which holds
the text, the rows and the "no matches" sentence; `Results` is the list (or the scroll pane around
it) that starts at its top for each new search.

```xml
<v:SearchBox Grid.Column="2"
             DataContext="{Binding GallerySearch}"
             Results="{Binding #GalleryScroller}"/>
...
<Panel>
    <ScrollViewer x:Name="GalleryScroller">...</ScrollViewer>
    <TextBlock Classes="noMatches"
               Text="{Binding GallerySearch.NoMatchesText}"
               IsVisible="{Binding GallerySearch.HasNoMatches}"/>
</Panel>
```

The magnifier marks the box and its placeholder ("Search gallery") is also its spoken name. The
placeholder is `#A0A0A0`: Fluent's own measured 2.3:1 to 2.5:1 on the box, under the 4.5:1 text
needs. The clear button keeps its place while hidden, so nothing moves when typing starts. Clearing,
by the button or Esc, leaves the cursor in the box. Esc skips a playing easter egg first
(`MainWindow` takes that key on its way down to the box).

### Row action buttons (inside list item DataTemplates)

```xml
<Button Classes="icon" Click="Handler" ToolTip.Tip="..." Padding="4,2" VerticalAlignment="Center">
    <PathIcon Data="..." Width="10" Height="10"/>
</Button>
```

### Gallery card buttons

```xml
<Button Classes="icon" Command="{Binding ...}" Padding="2" ToolTip.Tip="..." HorizontalContentAlignment="Center">
    <PathIcon Data="..." Width="10" Height="10"/>
</Button>
```

### On/off button

A button for something that is on or off (the heart, the ban) is an `OnOffButton`
(`PaperNexus.Shared/Views/`, both apps), so a screen reader says whether it is on (issue #272):

```xml
<v:OnOffButton Classes="icon"
               Command="{Binding ToggleBanCommand}"
               IsChecked="{Binding IsBanned, Mode=OneWay}"
               Padding="6" ToolTip.Tip="Ban from rotation">
    <PathIcon Data="..." Foreground="{Binding IsBanned, Converter={StaticResource BanColorConverter}}"/>
</v:OnOffButton>
```

- **Its words never change.** The state is said beside them ("Ban from rotation, toggle button,
  pressed"), so words that changed with it would contradict it.
- **`IsChecked` is what is saved, bound one way.** A press only runs the command; the button never
  turns itself over, so after a change that failed it still shows and says what is saved.
- **It is styled as a `Button`:** it takes `Button`'s theme and every `Button` style, and looks the
  same on and off. The icon shows the state to the eye.

A button that only acts, such as "Remove from favorites" on a Favorites card, stays a `Button`.

### Footer buttons

```xml
<Button Classes="icon" Command="{Binding ...}" ToolTip.Tip="..." Padding="5,2" Opacity="0.6">
    <PathIcon Data="..." Width="14" Height="14"/>
</Button>
```

**Every `Button` must have `ToolTip.Tip`.** Tray `NativeMenuItem`s are exempt. A button that shows
only an icon also has `Classes="icon"`, which makes its tooltip its spoken name ("Accessible names"
below).

---

## Tab Headers

```xml
<TabItem Header="Tab Name">
    <TabItem.Icon>
        <PathIcon Data="..." Width="14" Height="14"/>
    </TabItem.Icon>
    ...
</TabItem>
```

The `Header` is the tab's name as plain text and the icon goes in `TabItem.Icon`, so a screen
reader says the name the tab shows (issue #260). Avalonia names a tab from
`AutomationProperties.Name`, then from the `TextBlock` its header shows, then from the first text
on the tab's page; a header built from a panel holding an icon and a `TextBlock` has no text of its
own, so the settings window's tabs were announced as the first source's name, the first picture's
title or "TabItem". `MainWindow` gives its tabs a `HeaderTemplate` that shows the name at size 11:

```xml
<Style Selector="TabItem">
    <Setter Property="HeaderTemplate">
        <DataTemplate x:DataType="x:String">
            <TextBlock Text="{Binding}" FontSize="11"/>
        </DataTemplate>
    </Setter>
</Style>
```

It also overrides `TabItemIconVisualMargin` (`0,0,-3,0`) so the icon sits where it did and the gap
to the name stays 5 pixels: Fluent puts 8 pixels between icon and header and pulls the icon 2
pixels out on each side.

---

## Accessible names

Every control a person can reach in a desktop window has a name, taken from the words on screen
(issue #267). `Views/AccessibleNames.axaml` holds the rules for every window: a control with no name
is silent instead of being announced by its class name, `Button.icon` is named by its tooltip, and a
number box's inner text box and arrows are named. The rest is set where the control is written:

| Control | Name |
|---|---|
| Button showing only an icon | `Classes="icon"`; the tooltip is the name, and a changed tooltip changes it |
| On/off button (`OnOffButton`) | As a button showing only an icon, with a tooltip whose words never change; its state is said beside them |
| Button showing text | Nothing to set, and no `icon` class: its text is its name |
| Field with a label above it | `AutomationProperties.LabeledBy="{Binding #FolderLabel}"`, the label's `x:Name` |
| Field with no label of its own | `AutomationProperties.Name="Interval unit"` |
| Drop-down list | As any field; use `NonScrollableComboBox`, which also tells a screen reader its choice (issue #288). Never put the choice in the name |
| Search box | Nothing to set: `SearchBox` is named by its list's `SearchLabel` |
| Tab list | `AutomationProperties.Name="Wallpapers"` |
| List on a tab | `AutomationProperties.Name`, the tab's name |
| `ListBox` row | A `ListBoxItem` style setting `AutomationProperties.Name` to the row's title; without it the row is announced as its view model's type name |
| Check box with no text | `AutomationProperties.Name`, the title of the row it is in |
| Picture | `AutomationProperties.Name`, the picture's title |

```xml
<TextBlock x:Name="FolderLabel" Text="Folder" FontSize="12" Opacity="0.6"/>
<TextBox Text="{Binding Folder}" AutomationProperties.LabeledBy="{Binding #FolderLabel}"/>
```

---

## Status line

Each screen that confirms its actions owns one `StatusLine` (`PaperNexus.Shared/ViewModels/`), shown by
`StatusLineView` (`PaperNexus.Shared/Views/`): the desktop's status bar and the strip under a phone
tab's list. What worked shows for three seconds; a "working" line holds until the next; **a failure
stays until the person closes it with its cross or something they do afterwards works** (issue #278).
The newest failure replaces the one before.

An action takes its start before it does anything and hands it over with its result, so the late
result of something already under way (a download finishing, the save of the very change that failed)
does not take a failure away:

```csharp
var started = ActionStart.Now();
try
{
    await _sources.DeleteAsync(item.Key);
    Status.Show("Settings saved.", StatusTone.Success, started);
}
catch (Exception ex)
{
    _logger.LogError(ex, "Deleting the source {Name} failed.", item.Name);
    Status.ShowFailure(FailureSentences.SourceNotDeleted);
}
```

- **An action that works without a line** (a card's heart on the desktop, a page opened in the browser)
  calls `Status.ActionWorked(started)`, so it takes an earlier failure away too.
- **A result nobody asked for** (the gallery listed because its tab was opened) passes
  `ActionStart.ByItself`.
- **A command never waits for its line to go.** Its button would stay dimmed for as long as a failure
  shows.
- **On the desktop** nothing in the footer moves when a line comes or goes: the line reaches into the
  gap above the footer. Words that need more than two rows are cut, with the whole sentence in the tooltip.
- **A screen reader** is told each line on Android, and on Windows by Avalonia's source (not checked on
  Windows). Avalonia 12.2.2 announces nothing on Linux (issue #281), where the line and its "Close
  message" button are read when the person moves to them.

---

## Failure sentences

An exception's own message never reaches a screen (issue #276). It is written for developers, it
can name a file path, and the phone's Release build has only the messages' names
(`UnauthorizedAccess_IODenied_Path`; `docs/android.md`, "Failure messages"). When an action fails,
log the exception and show a sentence from `FailureSentences`
(`PaperNexus.Shared/ViewModels/FailureSentences.cs`), the one home of these words for both apps:

```csharp
catch (Exception ex)
{
    _logger.LogError(ex, "Deleting the source {Name} failed.", item.Name);
    Status.ShowFailure(FailureSentences.SourceNotDeleted);
}
```

- **Say what did not happen, then what to do:** "Could not save the source. Check your free space and
  try again." Use the words on the screen ("wallpaper", "source", "favorites").
- **A save** ends with "Check your free space and try again." Anything else ends with "Try again."
  or the one thing to check.
- **True for every failure that can reach it.** An action that can half succeed says which half
  happened: "Wallpaper changed, but your settings could not be saved. ..." Its service tells the
  halves apart by exception type (`WallpaperNotSavedException`, `DeleteNotSavedException`,
  `NextWallpaperNotSetException`).
- **The phone's long-press pop-up** says only what happened, in few words and without what to do
  ("Wallpaper changed, but not saved."), because Android cuts a pop-up after two lines. Its sentences
  are the `PopUp` ones in `FailureSentences`, each beside the full one. Check a new one at font scale 2.0.
- **A refusal the app decides itself** ("URL is required.") is not an exception and keeps its words
  where its rule is.
- **The log entry** holds no secret and no web address's query.

---

## Lists

```xml
<ListBox ItemsSource="{Binding Items}"
         SelectedItem="{Binding SelectedItem}"
         Background="#1E1E1E"
         BorderBrush="#555"
         BorderThickness="1">
```

Row DataTemplates: use `Margin="2,4"` on the root element inside each item.

---

## Indented Sub-settings

Indent child settings under a parent toggle with `Margin="24,0,0,0"` and hide with `IsVisible`:

```xml
<StackPanel Spacing="8" Margin="24,0,0,0" IsVisible="{Binding ParentEnabled}">
    <!-- child settings -->
</StackPanel>
```
