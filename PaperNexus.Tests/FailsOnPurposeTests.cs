using Xunit;

namespace PaperNexus.Tests;

// Fails on purpose, to show that a failing test turns the required build check red (issue #297). The
// next commit removes it.
public class FailsOnPurposeTests
{
    [Fact]
    public void ThisTestFailsOnPurpose()
    {
        Assert.Fail("Failing on purpose to prove the build check (issue #297).");
    }
}
