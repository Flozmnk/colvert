using Colvert.Core.Emotion;
using Colvert.Core.Vitals;

namespace Colvert.Tests;

public class MoodResolverTests
{
    private static Needs Fine() => new() { Satiety = 60, Energy = 60, Happiness = 60, Fun = 60 };
    private static readonly MoodFlags None = new(Asleep: false, Sulking: false);

    [Fact]
    public void Sulking_beats_everything()
    {
        var n = Fine(); n.Energy = 10;
        Assert.Equal(Mood.Sulking, MoodResolver.Resolve(n, new MoodFlags(Asleep: true, Sulking: true)));
    }

    [Fact]
    public void Asleep_beats_needs()
    {
        var n = Fine(); n.Satiety = 10;
        Assert.Equal(Mood.Asleep, MoodResolver.Resolve(n, new MoodFlags(Asleep: true, Sulking: false)));
    }

    [Fact]
    public void Low_energy_is_sleepy_before_hungry()
    {
        var n = Fine(); n.Energy = 19; n.Satiety = 10;
        Assert.Equal(Mood.Sleepy, MoodResolver.Resolve(n, None));
    }

    [Fact]
    public void Low_satiety_is_hungry_before_bored()
    {
        var n = Fine(); n.Satiety = 24; n.Fun = 10;
        Assert.Equal(Mood.Hungry, MoodResolver.Resolve(n, None));
    }

    [Fact]
    public void Low_fun_is_bored()
    {
        var n = Fine(); n.Fun = 29; n.Happiness = 90;
        Assert.Equal(Mood.Bored, MoodResolver.Resolve(n, None));
    }

    [Fact]
    public void High_happiness_is_happy()
    {
        var n = Fine(); n.Happiness = 76;
        Assert.Equal(Mood.Happy, MoodResolver.Resolve(n, None));
    }

    [Fact]
    public void Low_happiness_is_sad()
    {
        var n = Fine(); n.Happiness = 29;
        Assert.Equal(Mood.Sad, MoodResolver.Resolve(n, None));
    }

    [Fact]
    public void Thresholds_are_strict()
    {
        var n = Fine(); n.Energy = 20; n.Satiety = 25; n.Fun = 30; n.Happiness = 75;
        Assert.Equal(Mood.Neutral, MoodResolver.Resolve(n, None));
    }
}
