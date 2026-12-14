using Colvert.Core.Dialogue;

namespace Colvert.Tests;

public class DialogueTests
{
    private static readonly DialogueBank Bank = DialogueBank.LoadDefault();
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    public static readonly string[] Required =
    {
        "intro", "thoughts", "pester1", "pester2", "pester3", "hungry", "sleepy", "petted",
        "fed_apple", "fed_cookie", "fed_cake", "fed_any", "ball", "click", "click_spam", "grabbed", "woken",
        "corner", "sulk", "reconcile", "morning", "noon", "afternoon", "evening", "night", "return",
        "return_long", "music", "typing", "winter", "newyear", "birthday_user", "birthday_pet", "gift", "level_up",
        "tickle", "ball_again", "ball_tired", "food_tease", "food_catch", "ouch", "hide_start", "hide_hint",
        "hide_found", "hide_timeout", "view", "curious",
    };

    [Fact]
    public void Bank_has_every_category_and_16_stories()
    {
        foreach (var c in Required) Assert.NotEmpty(Bank.Entries(c));
        Assert.Equal(16, Bank.Stories.Count);
        Assert.All(Bank.Stories, s => Assert.True(s.Lines.Count >= 3));
        Assert.Equal(8, Bank.Letters.Count);
        Assert.Equal(5, Bank.Entries("intro").Count);
    }

    [Fact]
    public void No_line_longer_than_90_chars()
    {
        foreach (var c in Bank.Categories)
            foreach (var entry in Bank.Entries(c))
                Assert.All(entry, b => Assert.InRange(b.Length, 1, 90));
        Assert.All(Bank.Stories.SelectMany(s => s.Lines), b => Assert.InRange(b.Length, 1, 90));
    }

    [Fact]
    public void Pick_avoids_last_3()
    {
        var picker = new DialoguePicker(Bank, new Random(7), () => "Flo");
        var history = new List<string>();
        for (int i = 0; i < 200; i++)
        {
            var line = string.Join("|", picker.Pick("thoughts"));
            Assert.DoesNotContain(line, history.TakeLast(3));
            history.Add(line);
        }
    }

    [Fact]
    public void Pick_single_entry_category_still_works()
    {
        var picker = new DialoguePicker(Bank, new Random(1), () => "Flo");
        Assert.NotEmpty(picker.Pick("afternoon"));
        Assert.NotEmpty(picker.Pick("afternoon"));
        Assert.Empty(picker.Pick("n'existe pas"));
    }

    [Fact]
    public void Fill_replaces_nickname_or_toi()
    {
        Assert.Equal("Salut Flo !", new DialoguePicker(Bank, new Random(1), () => " Flo ").Fill("Salut {surnom} !"));
        Assert.Equal("Salut toi !", new DialoguePicker(Bank, new Random(1), () => null).Fill("Salut {surnom} !"));
        Assert.Equal("Salut toi !", new DialoguePicker(Bank, new Random(1), () => "  ").Fill("Salut {surnom} !"));
    }

    [Fact]
    public void NextStory_skips_recent_and_records()
    {
        var picker = new DialoguePicker(Bank, new Random(3), () => "Flo");
        var told = new Dictionary<int, DateTime>();
        for (int i = 0; i < 16; i++) if (i != 5) told[i] = Now.AddDays(-1);

        var story = picker.NextStory(told, Now);
        Assert.NotNull(story);
        Assert.Equal(Bank.Stories[5].Lines.Count, story!.Count);
        Assert.Equal(Now, told[5]);
    }

    [Fact]
    public void No_story_when_all_told_recently()
    {
        var picker = new DialoguePicker(Bank, new Random(3), () => "Flo");
        var told = Enumerable.Range(0, 16).ToDictionary(i => i, _ => Now.AddDays(-2));
        Assert.Null(picker.NextStory(told, Now));
        Assert.NotNull(picker.NextStory(told, Now.AddDays(1.5)));
    }
}
