using Colvert.Core.Geometry;
using Colvert.Core.Play;
using Colvert.Core.World;
using Xunit;

namespace Colvert.Tests;

public class GamesTests
{
    private static readonly DateTime T0 = new(2026, 12, 14, 15, 0, 0);

    [Fact]
    public void Ball_play_stops_after_a_few_fetches()
    {
        var s = new PlaySession();
        s.Start(T0);
        for (int i = 0; i < PlaySession.MaxFetches - 1; i++) s.RegisterFetch(T0.AddSeconds(5 * i));
        Assert.False(s.Tired);
        s.RegisterFetch(T0.AddSeconds(30));
        Assert.True(s.Tired);
        Assert.True(s.JustGotTired);
    }

    [Fact]
    public void Ball_play_stops_after_a_while_even_without_fetches()
    {
        var s = new PlaySession();
        s.Start(T0);
        s.Tick(T0.AddSeconds(30), 80);
        Assert.False(s.Tired);
        s.Tick(T0.AddSeconds(80), 80);
        Assert.True(s.Tired);
    }

    [Fact]
    public void Tired_duck_wants_to_play_again_after_a_rest()
    {
        var s = new PlaySession();
        s.Start(T0);
        s.Tick(T0.AddSeconds(1), 10);       // trop fatigué
        Assert.True(s.Tired);
        s.Start(T0.AddSeconds(20));         // trop tôt : il reste fatigué
        Assert.True(s.Tired);
        s.Tick(T0.AddSeconds(200), 80);
        Assert.False(s.Tired);
    }

    [Theory]
    [InlineData(500, 1000, 500, 800, CatchPlanner.Verdict.CanJump)]
    [InlineData(500, 1000, 520, 960, CatchPlanner.Verdict.InReach)]
    [InlineData(500, 1000, 500, 500, CatchPlanner.Verdict.TooHigh)]
    [InlineData(500, 1000, 700, 800, CatchPlanner.Verdict.NotAbove)]
    public void Food_above_him(double px, double feet, double fx, double fy, CatchPlanner.Verdict expected)
        => Assert.Equal(expected, CatchPlanner.Judge(px, feet, fx, fy, 1));

    [Fact]
    public void Jump_reaches_the_food()
    {
        double g = 2200, feet = 1000, food = 750;
        double v = CatchPlanner.JumpSpeed(feet, food, g, 1);
        double apexRise = v * v / (2 * g);
        Assert.InRange(feet - apexRise - 85, food - 5, food + 5);
    }

    [Fact]
    public void Hide_spot_is_at_an_edge_of_the_screen()
    {
        var m = new MonitorInfo(0, new RectI(0, 0, 1920, 1080), new RectI(0, 0, 1920, 1040), 1);
        var rng = new Random(3);
        for (int i = 0; i < 30; i++)
        {
            var s = HideAndSeek.PickSpot(m, rng, 1);
            bool edge = s.X < 30 || s.X > 1890 || s.Y > 1040 + 20;
            Assert.True(edge, $"{s}");
            Assert.True(s.Facing == 1 || s.Facing == -1);
        }
    }

    [Fact]
    public void Only_big_falls_hurt()
    {
        Assert.False(Landing.IsHard(900, 1));
        Assert.True(Landing.IsHard(1500, 1));
        Assert.False(Landing.IsHard(1500, 1.5));
    }

    [Fact]
    public void Climb_route_goes_up_a_window_side_to_its_top()
    {
        var win = new WindowInfo(7, new RectI(600, 500, 1200, 1040));
        var platforms = new List<Platform> { new(7, PlatformKind.WindowTop, 500, 600, 1200, 600) };
        var r = ClimbPlanner.Find(400, 1040, new[] { win }, platforms, 1, new Random(1));
        Assert.NotNull(r);
        Assert.Equal(7, r!.Value.WindowId);
        Assert.Equal(500, r.Value.TopY);
        Assert.True(r.Value.LandX > 600 && r.Value.LandX < 1200);
    }

    [Fact]
    public void No_climb_on_windows_far_above_him()
    {
        var win = new WindowInfo(7, new RectI(600, 100, 1200, 400));
        var platforms = new List<Platform> { new(7, PlatformKind.WindowTop, 100, 600, 1200, 600) };
        Assert.Null(ClimbPlanner.Find(400, 1040, new[] { win }, platforms, 1, new Random(1)));
    }

    [Fact]
    public void Z_order_behind_windows_unless_he_decides()
    {
        var calm = new ZContext(false, false, false, false, false, null, false);
        Assert.Equal(ZLayer.Desktop, ZPolicy.Decide(calm, ZLayer.Desktop));
        Assert.Equal(ZLayer.AboveWindow, ZPolicy.Decide(calm with { StandingOnWindow = 4 }, ZLayer.Desktop));
        Assert.Equal(ZLayer.Front, ZPolicy.Decide(calm with { WantsAttention = true }, ZLayer.Desktop));
        Assert.Equal(ZLayer.Front, ZPolicy.Decide(calm with { Interacting = true }, ZLayer.Desktop));
        Assert.Equal(ZLayer.Front, ZPolicy.Decide(calm with { Airborne = true }, ZLayer.Front));
    }
}

public class PlayAnimationTests
{
    [Fact]
    public void Ouch_squashes_then_gets_up()
    {
        var hit = Colvert.Core.Animation.ProceduralAnimator.Compute(Colvert.Core.Behavior.PetState.Ouch, 0, 0.1, 0.1);
        var up = Colvert.Core.Animation.ProceduralAnimator.Compute(Colvert.Core.Behavior.PetState.Ouch, 3, 2.5, 2.5);
        Assert.True(hit.ScaleY < 0.7);
        Assert.InRange(up.ScaleY, 0.95, 1.05);
    }

    [Fact]
    public void Ouch_shows_dizzy_then_rubs_head()
    {
        var a = Colvert.Core.Animation.ClipChooser.Choose(Colvert.Core.Behavior.PetState.Ouch, Colvert.Core.Behavior.Pose.Sad,
            Colvert.Core.Emotion.Mood.Neutral, 0, false, 1, 0.5);
        var b = Colvert.Core.Animation.ClipChooser.Choose(Colvert.Core.Behavior.PetState.Ouch, Colvert.Core.Behavior.Pose.Sad,
            Colvert.Core.Emotion.Mood.Neutral, 0, false, 1, 2.0);
        Assert.Equal(5, a!.First);
        Assert.Equal(4, b!.First);
    }

    [Fact]
    public void Tickles_make_him_laugh_to_tears()
        => Assert.Equal("happy_tears", Colvert.Core.Animation.ClipChooser.Choose(Colvert.Core.Behavior.PetState.Tickled,
            Colvert.Core.Behavior.Pose.Laugh, Colvert.Core.Emotion.Mood.Neutral, 0, false)!.Name);
}

public class PlaySessionRestTests
{
    [Fact]
    public void After_a_rest_a_new_game_starts_from_zero()
    {
        var t0 = new DateTime(2026, 12, 14, 15, 0, 0);
        var s = new PlaySession();
        s.Start(t0);
        for (int i = 0; i < PlaySession.MaxFetches; i++) s.RegisterFetch(t0.AddSeconds(i));
        Assert.True(s.Tired);
        s.Tick(t0.AddSeconds(200), 80);
        Assert.False(s.Tired);
        s.RegisterFetch(t0.AddSeconds(201));
        Assert.False(s.Tired);
    }
}

public class HideSpotVisibilityTests
{
    [Fact]
    public void A_bit_of_him_always_shows()
    {
        var m = new MonitorInfo(0, new RectI(0, 0, 1920, 1080), new RectI(0, 0, 1920, 1040), 1);
        var rng = new Random(5);
        double s = HideAndSeek.Shrink;
        for (int i = 0; i < 40; i++)
        {
            var spot = HideAndSeek.PickSpot(m, rng, 1);
            double visible = spot.Edge switch
            {
                HideEdge.Left => (spot.X + 40 * s) / (80 * s),
                HideEdge.Right => (1920 - (spot.X - 40 * s)) / (80 * s),
                _ => (1040 - (spot.Y - 100 * s)) / (100 * s),
            };
            Assert.InRange(visible, 0.35, 0.5);
        }
    }
}
