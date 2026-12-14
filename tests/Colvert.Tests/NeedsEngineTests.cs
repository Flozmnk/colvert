using Colvert.Core.Vitals;

namespace Colvert.Tests;

public class NeedsEngineTests
{
    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);
    private static readonly NeedsContext Calm = new(UserActive: false, CaredRecently: false, Asleep: false);

    private static Needs Make(double s = 80, double e = 80, double h = 70, double f = 70) =>
        new() { Satiety = s, Energy = e, Happiness = h, Fun = f };

    [Fact]
    public void Satiety_drops_10_per_hour()
    {
        var n = Make();
        NeedsEngine.Tick(n, OneHour, Calm);
        Assert.Equal(70, n.Satiety, 6);
    }

    [Fact]
    public void Energy_drops_6_awake_and_gains_25_asleep()
    {
        var awake = Make(e: 50);
        NeedsEngine.Tick(awake, OneHour, Calm);
        Assert.Equal(44, awake.Energy, 6);

        var asleep = Make(e: 50);
        NeedsEngine.Tick(asleep, OneHour, Calm with { Asleep = true });
        Assert.Equal(75, asleep.Energy, 6);
    }

    [Fact]
    public void Fun_drops_12_when_user_active_and_not_cared_else_3()
    {
        var ignored = Make(f: 60);
        NeedsEngine.Tick(ignored, OneHour, new NeedsContext(UserActive: true, CaredRecently: false, Asleep: false));
        Assert.Equal(48, ignored.Fun, 6);

        var cared = Make(f: 60);
        NeedsEngine.Tick(cared, OneHour, new NeedsContext(UserActive: true, CaredRecently: true, Asleep: false));
        Assert.Equal(57, cared.Fun, 6);

        var away = Make(f: 60);
        NeedsEngine.Tick(away, OneHour, Calm);
        Assert.Equal(57, away.Fun, 6);
    }

    [Fact]
    public void Happiness_moves_10_percent_toward_mean_per_hour()
    {
        var n = Make(s: 80, e: 80, h: 30, f: 80);
        NeedsEngine.Tick(n, OneHour, Calm);
        // après usure : S=70, E=74, F=77 → moyenne 73,667 ; 30 + 43,667 × 0,10
        Assert.Equal(34.3667, n.Happiness, 3);
    }

    [Fact]
    public void Never_below_10_never_above_100()
    {
        var low = Make(s: 12, e: 11, h: 10, f: 10);
        NeedsEngine.Tick(low, TimeSpan.FromHours(5), Calm);
        Assert.All(new[] { low.Satiety, low.Energy, low.Happiness, low.Fun }, v => Assert.True(v >= 10));

        var high = Make(s: 95, e: 95, h: 98, f: 99);
        NeedsEngine.Feed(high, FoodKind.Cake);
        NeedsEngine.Pet(high);
        Assert.All(new[] { high.Satiety, high.Happiness, high.Fun }, v => Assert.True(v <= 100));
    }

    [Theory]
    [InlineData(FoodKind.Apple, 25)]
    [InlineData(FoodKind.Cookie, 30)]
    [InlineData(FoodKind.Cake, 40)]
    public void Feed_values(FoodKind kind, double gain)
    {
        var n = Make(s: 30, h: 50);
        NeedsEngine.Feed(n, kind);
        Assert.Equal(30 + gain, n.Satiety, 6);
        Assert.Equal(60, n.Happiness, 6);
    }

    [Fact]
    public void Care_actions_values()
    {
        var n = Make(h: 50, f: 50);
        NeedsEngine.Pet(n);
        Assert.Equal((60.0, 55.0), (n.Fun, n.Happiness));
        NeedsEngine.Click(n);
        Assert.Equal(63, n.Fun, 6);
        NeedsEngine.BallKick(n);
        Assert.Equal(69, n.Fun, 6);
        NeedsEngine.ClickSpam(n);
        Assert.Equal(50, n.Happiness, 6);
    }

    [Fact]
    public void Offline_counts_25_percent_capped_48h()
    {
        var tenDays = Make();
        NeedsEngine.ApplyOffline(tenDays, TimeSpan.FromDays(10));
        var twoDays = Make();
        NeedsEngine.ApplyOffline(twoDays, TimeSpan.FromHours(48));
        Assert.Equal(twoDays.Satiety, tenDays.Satiety, 6);
        Assert.Equal(twoDays.Happiness, tenDays.Happiness, 6);

        var fourHours = Make();
        NeedsEngine.ApplyOffline(fourHours, TimeSpan.FromHours(4));
        var manual = Make();
        NeedsEngine.Tick(manual, OneHour, Calm with { Asleep = true });
        Assert.Equal(manual.Satiety, fourHours.Satiety, 6);
        Assert.Equal(manual.Energy, fourHours.Energy, 6);
    }

    [Fact]
    public void Negative_offline_elapsed_is_noop()
    {
        var n = Make();
        NeedsEngine.ApplyOffline(n, TimeSpan.FromHours(-30));
        Assert.Equal((80.0, 80.0, 70.0, 70.0), (n.Satiety, n.Energy, n.Happiness, n.Fun));
    }
}
