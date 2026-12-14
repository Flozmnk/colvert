using Colvert.Core.Geometry;
using Colvert.Core.Physics;
using Colvert.Core.World;

namespace Colvert.Tests;

public class JumpPlannerTests
{
    private static readonly MonitorInfo Main = new(0, new RectI(0, 0, 1920, 1080), new RectI(0, 0, 1920, 1032), 1.0);
    private static readonly PhysicsParams NoDrag = new(AirDrag: 0);

    private static Body Simulate(double x0, double y0, (double vx, double vy) v, Platform[] platforms)
    {
        var b = new Body { X = x0, Y = y0, Vx = v.vx, Vy = v.vy };
        for (int i = 0; i < 30 * 5 && !b.Grounded; i++)
            PhysicsEngine.Step(b, platforms, new[] { Main }, NoDrag, 1.0 / 30);
        return b;
    }

    [Fact]
    public void Simulated_jump_lands_on_target_platform()
    {
        var target = new Platform(9, PlatformKind.WindowTop, 600, 900, 1300, 900);
        var plan = JumpPlanner.Plan(500, 1032, 1100, 600, 2200, 700, 60);
        Assert.NotNull(plan);

        var b = Simulate(500, 1032, plan!.Value, new[] { target, new Platform(-1, PlatformKind.Floor, 1032, 0, 1920, 0) });
        Assert.True(b.Grounded);
        Assert.Equal<long?>(9, b.StandingOn);
        Assert.InRange(b.X, 1100 - 12, 1100 + 12);
    }

    [Fact]
    public void Jump_too_high_returns_null() =>
        Assert.Null(JumpPlanner.Plan(500, 1032, 600, 200, 2200, 700, 60));

    [Fact]
    public void Jump_down_is_possible()
    {
        var plan = JumpPlanner.Plan(500, 400, 300, 1032, 2200, 700, 60);
        Assert.NotNull(plan);
        Assert.True(plan!.Value.vx < 0);
        Assert.True(plan.Value.vy < 0);
    }
}
