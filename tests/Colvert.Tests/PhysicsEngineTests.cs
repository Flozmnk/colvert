using Colvert.Core.Geometry;
using Colvert.Core.Physics;
using Colvert.Core.World;

namespace Colvert.Tests;

public class PhysicsEngineTests
{
    private static readonly MonitorInfo Main = new(0, new RectI(0, 0, 1920, 1080), new RectI(0, 0, 1920, 1032), 1.0);
    private static readonly MonitorInfo[] Mons = { Main };
    private static readonly PhysicsParams Pet = new();
    private static Platform Top(long id, int y, int x1, int x2, int left) => new(id, PlatformKind.WindowTop, y, x1, x2, left);

    [Fact]
    public void Falls_under_gravity()
    {
        var b = new Body { X = 500, Y = 300 };
        PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 0.1);

        Assert.Equal(220, b.Vy, 6);
        Assert.True(b.Y > 300);
        Assert.False(b.Grounded);
    }

    [Fact]
    public void Lands_on_platform_crossed_this_step()
    {
        var b = new Body { X = 500, Y = 195, Vy = 300 };
        var r = PhysicsEngine.Step(b, new[] { Top(7, 200, 0, 1000, 0) }, Mons, Pet, 0.05);

        Assert.True(r.Landed);
        Assert.True(r.ImpactSpeed > 300);
        Assert.Equal(200, b.Y);
        Assert.Equal(0, b.Vy);
        Assert.True(b.Grounded);
        Assert.Equal<long?>(7, b.StandingOn);
    }

    [Fact]
    public void Lands_on_highest_platform_crossed()
    {
        var b = new Body { X = 500, Y = 190, Vy = 2000 };
        PhysicsEngine.Step(b, new[] { Top(1, 260, 0, 1000, 0), Top(2, 220, 0, 1000, 0) }, Mons, Pet, 0.05);

        Assert.Equal<long?>(2, b.StandingOn);
    }

    [Fact]
    public void Does_not_land_when_moving_up()
    {
        var b = new Body { X = 500, Y = 205, Vy = -800 };
        var r = PhysicsEngine.Step(b, new[] { Top(7, 200, 0, 1000, 0) }, Mons, Pet, 0.01);

        Assert.False(r.Landed);
        Assert.False(b.Grounded);
        Assert.True(b.Y < 205);
    }

    [Fact]
    public void Rides_platform_that_moves()
    {
        var b = new Body { X = 150, Y = 200, Grounded = true, StandingOn = 7, AnchorDx = 50 };
        PhysicsEngine.Step(b, new[] { Top(7, 250, 160, 560, 160) }, Mons, Pet, 1.0 / 30);

        Assert.True(b.Grounded);
        Assert.Equal(210, b.X, 6);
        Assert.Equal(250, b.Y);
    }

    [Fact]
    public void Walking_moves_along_platform()
    {
        var b = new Body { X = 300, Y = 200, Grounded = true, StandingOn = 7, AnchorDx = 200, Vx = 60 };
        PhysicsEngine.Step(b, new[] { Top(7, 200, 100, 900, 100) }, Mons, Pet, 0.5);

        Assert.Equal(330, b.X, 6);
        Assert.Equal(230, b.AnchorDx, 6);
    }

    [Fact]
    public void Falls_when_platform_disappears()
    {
        var b = new Body { X = 150, Y = 200, Grounded = true, StandingOn = 7, AnchorDx = 50 };
        var r = PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 1.0 / 30);

        Assert.True(r.LostSupport);
        Assert.False(b.Grounded);
        Assert.Null(b.StandingOn);
    }

    [Fact]
    public void Bounces_when_restitution_set()
    {
        var ball = new PhysicsParams(Restitution: 0.6);
        var b = new Body { X = 500, Y = 199, Vy = 1000 };
        var r = PhysicsEngine.Step(b, new[] { Top(7, 200, 0, 1000, 0) }, Mons, ball, 0.002);

        Assert.True(r.Landed);
        Assert.InRange(b.Vy, -606, -600);
        Assert.False(b.Grounded);
    }

    [Fact]
    public void Held_body_is_not_moved()
    {
        var b = new Body { X = 500, Y = 300, Vy = 100, Held = true };
        PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 0.1);

        Assert.Equal(500, b.X);
        Assert.Equal(300, b.Y);
    }

    [Fact]
    public void Body_outside_all_monitors_is_rescued()
    {
        var b = new Body { X = 5000, Y = 300, Vx = 900 };
        var r = PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 0.1);

        Assert.True(r.Rescued);
        Assert.InRange(b.X, 40, 1880);
        Assert.Equal(120, b.Y);
        Assert.Equal(0, b.Vx);
    }

    [Fact]
    public void Body_fallen_far_below_screen_is_rescued()
    {
        var b = new Body { X = 500, Y = 1500 };
        var r = PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 0.1);

        Assert.True(r.Rescued);
    }

    [Fact]
    public void Horizontal_clamped_to_monitor_edges()
    {
        var b = new Body { X = 1870, Y = 500, Vx = 1000 };
        PhysicsEngine.Step(b, Array.Empty<Platform>(), Mons, Pet, 0.1);

        Assert.True(b.X <= 1880);
        Assert.Equal(0, b.Vx);
    }

    [Fact]
    public void Crosses_into_adjacent_monitor()
    {
        var second = new MonitorInfo(1, new RectI(1920, 0, 3840, 1080), new RectI(1920, 0, 3840, 1080), 1.0);
        var b = new Body { X = 1900, Y = 500, Vx = 1000 };
        PhysicsEngine.Step(b, Array.Empty<Platform>(), new[] { Main, second }, Pet, 0.1);

        Assert.True(b.X > 1920);
    }
}
