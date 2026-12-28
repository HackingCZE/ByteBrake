using System.Reflection;
using Xunit;

namespace ByteBrake.Tests;

public class SkeletonTests
{
    // Core is still empty, so this only proves the project wiring. Replace it with the first real Core test.
    [Fact]
    public void CoreAssemblyLoads()
    {
        Assert.NotNull(Assembly.Load("ByteBrake.Core"));
    }
}
