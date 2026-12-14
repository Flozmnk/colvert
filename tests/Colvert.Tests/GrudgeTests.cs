using Colvert.Core.Bond;

namespace Colvert.Tests;

public class GrudgeTests
{
    [Fact]
    public void Punish_adds_30_capped_at_100()
    {
        var g = new Grudge();
        g.Punish();
        Assert.Equal(30, g.Value);
        for (int i = 0; i < 5; i++) g.Punish();
        Assert.Equal(100, g.Value);
    }

    [Fact]
    public void Care_removes_2_and_days_remove_10()
    {
        var g = new Grudge(50);
        g.Care();
        Assert.Equal(48, g.Value);
        g.Decay(TimeSpan.FromDays(2));
        Assert.Equal(28, g.Value, 6);
        g.Decay(TimeSpan.FromDays(10));
        Assert.Equal(0, g.Value);
    }

    [Fact]
    public void Negative_decay_is_ignored()
    {
        var g = new Grudge(40);
        g.Decay(TimeSpan.FromDays(-3));
        Assert.Equal(40, g.Value);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(50, 2)]
    [InlineData(100, 3)]
    public void Pressure_factor(double value, double factor) =>
        Assert.Equal(factor, new Grudge(value).PressureFactor, 6);
}
