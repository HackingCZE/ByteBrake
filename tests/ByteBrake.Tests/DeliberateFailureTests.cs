using Xunit;

namespace ByteBrake.Tests;

public class DeliberateFailureTests
{
    [Fact]
    public void FailsOnPurpose()
    {
        Assert.Fail("Deliberate failure to prove that the required check blocks merging.");
    }
}
