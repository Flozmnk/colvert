using Colvert.Core.Attention;

namespace Colvert.Tests;

public class AttentionEngineTests
{
    private static readonly TimeSpan Long = TimeSpan.FromHours(1);
    private static AttentionInput Bored(bool active = true, bool blocked = false, double factor = 1, TimeSpan? sinceCare = null) =>
        new(Fun: 20, UserActive: active, Blocked: blocked, SinceCare: sinceCare ?? Long, PressureFactor: factor);

    private static void Run(AttentionEngine a, AttentionInput i, double seconds)
    {
        for (int s = 0; s < seconds; s++) a.Tick(i, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Levels_at_5_10_20_minutes()
    {
        var a = new AttentionEngine();
        Run(a, Bored(), 299);
        Assert.Equal(0, a.Level);
        Run(a, Bored(), 1);
        Assert.Equal(1, a.Level);
        Run(a, Bored(), 300);
        Assert.Equal(2, a.Level);
        Run(a, Bored(), 600);
        Assert.Equal(3, a.Level);
    }

    [Fact]
    public void Grudge_speeds_up_pressure()
    {
        var a = new AttentionEngine();
        Run(a, Bored(factor: 2), 150);
        Assert.Equal(1, a.Level);
    }

    [Fact]
    public void Fun_high_resets()
    {
        var a = new AttentionEngine();
        Run(a, Bored(), 700);
        a.Tick(Bored() with { Fun = 35 }, TimeSpan.FromSeconds(1));
        Assert.Equal(0, a.Pressure);
    }

    [Fact]
    public void Blocked_resets()
    {
        var a = new AttentionEngine();
        Run(a, Bored(), 700);
        a.Tick(Bored(blocked: true), TimeSpan.FromSeconds(1));
        Assert.Equal(0, a.Level);
    }

    [Fact]
    public void Recent_care_keeps_him_calm_15_minutes()
    {
        var a = new AttentionEngine();
        Run(a, Bored(sinceCare: TimeSpan.FromMinutes(14)), 600);
        Assert.Equal(0, a.Pressure);
        Run(a, Bored(sinceCare: TimeSpan.FromMinutes(15)), 10);
        Assert.Equal(10, a.Pressure, 6);
    }

    [Fact]
    public void Inactive_user_freezes_pressure()
    {
        var a = new AttentionEngine();
        Run(a, Bored(), 100);
        Run(a, Bored(active: false), 1000);
        Assert.Equal(100, a.Pressure, 6);
    }

    [Fact]
    public void Reset_clears()
    {
        var a = new AttentionEngine();
        Run(a, Bored(), 1300);
        a.Reset();
        Assert.Equal(0, a.Level);
    }

    [Fact]
    public void ForceLevel_jumps_to_level()
    {
        var a = new AttentionEngine();
        a.ForceLevel(3);
        Assert.Equal(3, a.Level);
        a.ForceLevel(1);
        Assert.Equal(1, a.Level);
        a.ForceLevel(0);
        Assert.Equal(0, a.Level);
    }
}
