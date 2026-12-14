using Colvert.Core.Geometry;
using Colvert.Core.World;

namespace Colvert.Tests;

public class PlatformBuilderTests
{
    private static MonitorInfo Mon(int index, int l, int t, int r, int b, int taskbar = 48) =>
        new(index, new RectI(l, t, r, b), new RectI(l, t, r, b - taskbar), 1.0);

    private static readonly MonitorInfo Main = Mon(0, 0, 0, 1920, 1080);

    private static IReadOnlyList<Platform> Build(params WindowInfo[] windows) =>
        PlatformBuilder.Build(new WorldSnapshot(windows, new[] { Main }));

    [Fact]
    public void Floor_per_monitor_at_workarea_bottom()
    {
        var second = Mon(1, 1920, 0, 3840, 1080, taskbar: 0);
        var ps = PlatformBuilder.Build(new WorldSnapshot(Array.Empty<WindowInfo>(), new[] { Main, second }));

        Assert.Equal(2, ps.Count);
        Assert.All(ps, p => Assert.Equal(PlatformKind.Floor, p.Kind));
        Assert.Contains(ps, p => p.OwnerId == -1 && p.Y == 1032 && p.X1 == 0 && p.X2 == 1920);
        Assert.Contains(ps, p => p.OwnerId == -2 && p.Y == 1080 && p.X1 == 1920 && p.X2 == 3840);
    }

    [Fact]
    public void Window_top_is_platform()
    {
        var ps = Build(new WindowInfo(42, new RectI(100, 200, 500, 600)));

        var top = Assert.Single(ps, p => p.Kind == PlatformKind.WindowTop);
        Assert.Equal(new Platform(42, PlatformKind.WindowTop, 200, 100, 500, 100), top);
    }

    [Fact]
    public void Occluded_part_is_removed()
    {
        // B est au-dessus (premier dans la liste), A en dessous.
        var ps = Build(
            new WindowInfo(2, new RectI(300, 150, 700, 400)),
            new WindowInfo(1, new RectI(100, 200, 500, 600)));

        var a = Assert.Single(ps, p => p.OwnerId == 1);
        Assert.Equal(100, a.X1);
        Assert.Equal(300, a.X2);
        Assert.Single(ps, p => p.OwnerId == 2);
    }

    [Fact]
    public void Occlusion_in_the_middle_splits_the_top()
    {
        var ps = Build(
            new WindowInfo(2, new RectI(250, 100, 350, 400)),
            new WindowInfo(1, new RectI(100, 200, 500, 600)));

        var parts = ps.Where(p => p.OwnerId == 1).OrderBy(p => p.X1).ToList();
        Assert.Equal(2, parts.Count);
        Assert.Equal((100, 250), (parts[0].X1, parts[0].X2));
        Assert.Equal((350, 500), (parts[1].X1, parts[1].X2));
        Assert.All(parts, p => Assert.Equal(100, p.OwnerLeft));
    }

    [Fact]
    public void Fully_occluded_top_is_dropped()
    {
        var ps = Build(
            new WindowInfo(2, new RectI(0, 100, 900, 700)),
            new WindowInfo(1, new RectI(100, 200, 500, 600)));

        Assert.DoesNotContain(ps, p => p.OwnerId == 1);
    }

    [Fact]
    public void Window_below_top_edge_does_not_occlude()
    {
        // La fenêtre du dessus commence plus bas que le bord de A : A reste entière.
        var ps = Build(
            new WindowInfo(2, new RectI(0, 300, 900, 700)),
            new WindowInfo(1, new RectI(100, 200, 500, 600)));

        var a = Assert.Single(ps, p => p.OwnerId == 1);
        Assert.Equal((100, 500), (a.X1, a.X2));
    }

    [Fact]
    public void Segment_narrower_than_min_is_dropped()
    {
        var ps = Build(
            new WindowInfo(2, new RectI(130, 100, 900, 700)),
            new WindowInfo(1, new RectI(100, 200, 500, 600)));

        Assert.DoesNotContain(ps, p => p.OwnerId == 1); // il resterait [100,130] : 30 px < 40
    }

    [Fact]
    public void Top_outside_every_workarea_is_dropped()
    {
        var maximized = new WindowInfo(1, new RectI(-8, -8, 1928, 1040));
        var ps = Build(maximized);

        Assert.DoesNotContain(ps, p => p.OwnerId == 1);
    }

    [Fact]
    public void Floor_on_monitor_with_negative_coordinates()
    {
        var left = Mon(1, -1920, 0, 0, 1080, taskbar: 40);
        var ps = PlatformBuilder.Build(new WorldSnapshot(
            new[] { new WindowInfo(5, new RectI(-1500, 300, -900, 800)) },
            new[] { Main, left }));

        Assert.Contains(ps, p => p.OwnerId == -2 && p.Y == 1040 && p.X1 == -1920 && p.X2 == 0);
        Assert.Contains(ps, p => p.OwnerId == 5 && p.X1 == -1500 && p.X2 == -900 && p.Y == 300);
    }
}
