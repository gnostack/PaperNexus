using Xunit;

namespace PaperNexus.Tests;

// Guards the place in the version egg's messages (EasterEggs.NextVersionMessage), one counter for the
// whole test process. EasterEggTests checks that two messages in a row differ, and every version egg
// another test makes (EasterEggShows.Version, five taps on the version) moves the counter. xUnit runs
// the classes of one collection one after another, so every test class that makes one belongs here
// (issue #294); the Headless Avalonia collection runs alone and needs no place in it.
[CollectionDefinition(Name)]
public sealed class VersionMessageCollection
{
    public const string Name = "Version egg messages";
}
