using Colvert.Core.Life;

namespace Colvert.Tests;

public class ClockTests
{
    [Theory]
    [InlineData(7, 0, DayPeriod.Morning)]
    [InlineData(11, 29, DayPeriod.Morning)]
    [InlineData(11, 30, DayPeriod.Noon)]
    [InlineData(15, 0, DayPeriod.Afternoon)]
    [InlineData(20, 0, DayPeriod.Evening)]
    [InlineData(23, 30, DayPeriod.Night)]
    [InlineData(3, 0, DayPeriod.Night)]
    public void Periods(int h, int m, DayPeriod expected) =>
        Assert.Equal(expected, Clock.PeriodOf(new DateTime(2026, 12, 14, h, m, 0)));

    [Fact]
    public void Sleeps_between_midnight_and_7()
    {
        Assert.True(Clock.IsNightSleep(new DateTime(2026, 12, 15, 0, 10, 0)));
        Assert.True(Clock.IsNightSleep(new DateTime(2026, 12, 15, 6, 59, 0)));
        Assert.False(Clock.IsNightSleep(new DateTime(2026, 12, 15, 7, 0, 0)));
        Assert.False(Clock.IsNightSleep(new DateTime(2026, 12, 14, 23, 30, 0)));
        Assert.True(Clock.IsBedtime(new DateTime(2026, 12, 14, 23, 30, 0)));
    }

    [Fact]
    public void Night_after_midnight_belongs_to_previous_evening()
    {
        Assert.Equal(Clock.PeriodKey(new DateTime(2026, 12, 14, 23, 30, 0)),
                     Clock.PeriodKey(new DateTime(2026, 12, 15, 2, 0, 0)));
        Assert.NotEqual(Clock.PeriodKey(new DateTime(2026, 12, 14, 9, 0, 0)),
                        Clock.PeriodKey(new DateTime(2026, 12, 15, 9, 0, 0)));
    }
}

public class OccasionTests
{
    private static readonly DateOnly Birth = new(2026, 12, 14);

    [Fact]
    public void New_year_and_winter()
    {
        var o = Occasions.For(new DateOnly(2027, 1, 1), null, Birth);
        Assert.Contains(Occasion.NewYear, o);
        Assert.Contains(Occasion.Winter, o);
        Assert.Empty(Occasions.For(new DateOnly(2027, 6, 1), null, Birth));
    }

    [Fact]
    public void User_birthday_ignores_year()
    {
        var o = Occasions.For(new DateOnly(2027, 3, 14), new DateOnly(1996, 3, 14), Birth);
        Assert.Contains(Occasion.UserBirthday, o);
    }

    [Fact]
    public void Pet_birthday_only_from_first_anniversary()
    {
        Assert.DoesNotContain(Occasion.PetBirthday, Occasions.For(Birth, null, Birth));
        Assert.Contains(Occasion.PetBirthday, Occasions.For(new DateOnly(2027, 12, 14), null, Birth));
    }

    [Fact]
    public void Leap_day_birthday_on_28_feb()
    {
        Assert.Contains(Occasion.UserBirthday, Occasions.For(new DateOnly(2027, 2, 28), new DateOnly(2000, 2, 29), Birth));
        Assert.Contains(Occasion.UserBirthday, Occasions.For(new DateOnly(2028, 2, 29), new DateOnly(2000, 2, 29), Birth));
        Assert.DoesNotContain(Occasion.UserBirthday, Occasions.For(new DateOnly(2028, 2, 28), new DateOnly(2000, 2, 29), Birth));
    }

    [Theory]
    [InlineData("14-03", 14, 3)]
    [InlineData("1/12", 1, 12)]
    [InlineData(" 29.02 ", 29, 2)]
    public void Parse_day_month(string text, int day, int month)
    {
        var d = Occasions.ParseDayMonth(text);
        Assert.NotNull(d);
        Assert.Equal((day, month), (d!.Value.Day, d.Value.Month));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("32-01")]
    [InlineData("10-13")]
    [InlineData("demain")]
    public void Parse_invalid(string? text) => Assert.Null(Occasions.ParseDayMonth(text));
}

public class GiftTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Gift_needs_level_4_and_20_hours()
    {
        Assert.False(Gifts.ShouldGiveGift(DateTime.MinValue, Now, 3, 0));
        Assert.True(Gifts.ShouldGiveGift(DateTime.MinValue, Now, 4, 0));
        Assert.False(Gifts.ShouldGiveGift(Now.AddHours(-19), Now, 9, 0));
        Assert.False(Gifts.ShouldGiveGift(DateTime.MinValue, Now, 9, 0.5));
    }

    [Fact]
    public void Letter_needs_level_6_and_3_days()
    {
        Assert.False(Gifts.ShouldWriteLetter(DateTime.MinValue, Now, 5, 0));
        Assert.True(Gifts.ShouldWriteLetter(DateTime.MinValue, Now, 6, 0));
        Assert.False(Gifts.ShouldWriteLetter(Now.AddDays(-2), Now, 10, 0));
    }

    [Fact]
    public void Pick_prefers_new_items()
    {
        var owned = Gifts.Catalog.Skip(1).ToDictionary(g => g.Id, _ => 1);
        Assert.Equal(Gifts.Catalog[0].Id, Gifts.Pick(owned, new Random(1)).Id);
        var all = Gifts.Catalog.ToDictionary(g => g.Id, _ => 1);
        Assert.NotNull(Gifts.Pick(all, new Random(1)));
    }

    [Fact]
    public void Catalog_ids_are_unique() =>
        Assert.Equal(Gifts.Catalog.Count, Gifts.Catalog.Select(g => g.Id).Distinct().Count());
}

public class HabitTests
{
    [Theory]
    [InlineData("Spotify", "", true)]
    [InlineData("chrome", "Lofi hip hop - YouTube - Google Chrome", true)]
    [InlineData("chrome", "Gmail", false)]
    [InlineData(null, null, false)]
    public void Detects_music(string? process, string? title, bool expected) =>
        Assert.Equal(expected, Habits.IsMusic(process, title));

    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Tease_only_when_everything_allows_it()
    {
        var calm = TimeSpan.FromSeconds(5);
        Assert.True(Habits.CanTease(true, 7, 3, calm, DateTime.MinValue, Now, false, 0));
        Assert.False(Habits.CanTease(false, 7, 3, calm, DateTime.MinValue, Now, false, 0));
        Assert.False(Habits.CanTease(true, 6, 3, calm, DateTime.MinValue, Now, false, 0));
        Assert.False(Habits.CanTease(true, 7, 2, calm, DateTime.MinValue, Now, false, 0));
        Assert.False(Habits.CanTease(true, 7, 3, TimeSpan.FromSeconds(1), DateTime.MinValue, Now, false, 0));
        Assert.False(Habits.CanTease(true, 7, 3, calm, Now.AddMinutes(-5), Now, false, 0));
        Assert.False(Habits.CanTease(true, 7, 3, calm, DateTime.MinValue, Now, true, 0));
        Assert.False(Habits.CanTease(true, 7, 3, calm, DateTime.MinValue, Now, false, 40));
    }
}
