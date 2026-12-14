namespace Colvert.Tests;

public class SmokeTests
{
    [Fact]
    public void Core_assembly_loads()
    {
        Assert.NotNull(typeof(Colvert.Core.Geometry.RectI).Assembly);
    }
}
