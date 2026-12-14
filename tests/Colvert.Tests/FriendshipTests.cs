using Colvert.Core.Bond;

namespace Colvert.Tests;

public class FriendshipTests
{
    private static readonly DateTime T0 = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(49.9, 1)]
    [InlineData(50, 2)]
    [InlineData(120, 3)]
    [InlineData(219, 3)]
    [InlineData(220, 4)]
    [InlineData(1000, 8)]
    [InlineData(1800, 10)]
    [InlineData(99999, 10)]
    public void Levels_follow_thresholds(double points, int level) =>
        Assert.Equal(level, Friendship.LevelFor(points));

    [Fact]
    public void Event_gains()
    {
        var f = new Friendship();
        Assert.Equal(5, f.Apply(BondEvent.Feed, T0));
        Assert.Equal(2, f.Apply(BondEvent.BallKick, T0));
        Assert.Equal(1, f.Apply(BondEvent.TimeTogether, T0));
        Assert.Equal(2, f.Apply(BondEvent.Pet, T0));
        Assert.Equal(1, f.Apply(BondEvent.Click, T0));
        Assert.Equal(11, f.Points);
    }

    [Fact]
    public void Pet_capped_20_per_hour_then_resets()
    {
        var f = new Friendship();
        for (int i = 0; i < 30; i++) f.Apply(BondEvent.Pet, T0.AddMinutes(i));
        Assert.Equal(20, f.Points);
        f.Apply(BondEvent.Pet, T0.AddMinutes(61));
        Assert.Equal(22, f.Points);
    }

    [Fact]
    public void Click_capped_10_per_hour()
    {
        var f = new Friendship();
        for (int i = 0; i < 25; i++) f.Apply(BondEvent.Click, T0.AddMinutes(i));
        Assert.Equal(10, f.Points);
    }

    [Fact]
    public void Punish_removes_10_never_below_zero()
    {
        var f = new Friendship(15);
        Assert.Equal(-10, f.Apply(BondEvent.Punish, T0));
        Assert.Equal(-5, f.Apply(BondEvent.Punish, T0));
        Assert.Equal(0, f.Points);
    }

    [Fact]
    public void Features_unlock_at_their_level()
    {
        Assert.False(new Friendship(49).Has(Feature.SitOnWindows));
        Assert.True(new Friendship(50).Has(Feature.SitOnWindows));
        Assert.False(new Friendship(119).Has(Feature.JumpToWindows));
        Assert.True(new Friendship(120).Has(Feature.JumpToWindows));
        Assert.True(new Friendship(730).Has(Feature.Teasing));
    }

    [Fact]
    public void Progress_to_next()
    {
        Assert.Equal(0.5, new Friendship(25).ProgressToNext, 6);
        Assert.Equal(1, new Friendship(5000).ProgressToNext, 6);
    }

    [Fact]
    public void SetPoints_for_test_mode()
    {
        var f = new Friendship();
        f.SetPoints(730);
        Assert.Equal(7, f.Level);
        f.SetPoints(-5);
        Assert.Equal(0, f.Points);
    }
}
