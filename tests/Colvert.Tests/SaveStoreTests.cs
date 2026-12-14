using System.IO;
using Colvert.Core.Save;

namespace Colvert.Tests;

public sealed class SaveStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "colvert-tests-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static SaveData Sample(string nick = "Flo") => SaveData.New(Now) with
    {
        Nickname = nick,
        Needs = new NeedsDto(55, 66, 77, 44),
        DoNotDisturb = true,
    };

    [Fact]
    public void Roundtrip()
    {
        var store = new SaveStore(_dir);
        store.Save(Sample());
        var back = store.LoadOrCreate(Now.AddHours(3));

        Assert.Equal("Flo", back.Nickname);
        Assert.Equal(new NeedsDto(55, 66, 77, 44), back.Needs);
        Assert.True(back.DoNotDisturb);
        Assert.Equal(Now, back.BirthUtc);
    }

    [Fact]
    public void Missing_file_creates_new_with_birth_now()
    {
        var data = new SaveStore(_dir).LoadOrCreate(Now);
        Assert.Equal(Now, data.BirthUtc);
        Assert.Null(data.Nickname);
    }

    [Fact]
    public void Save_keeps_previous_as_bak()
    {
        var store = new SaveStore(_dir);
        store.Save(Sample("Premier"));
        store.Save(Sample("Second"));

        Assert.True(File.Exists(store.BackupPath));
        File.WriteAllText(store.SavePath, "{ cassé");
        Assert.Equal("Premier", store.LoadOrCreate(Now).Nickname);
    }

    [Fact]
    public void Corrupt_save_falls_back_to_bak()
    {
        var store = new SaveStore(_dir);
        store.Save(Sample("A"));
        store.Save(Sample("B"));
        File.WriteAllText(store.SavePath, "pas du json");

        var data = store.LoadOrCreate(Now);
        Assert.Equal("A", data.Nickname);
        Assert.True(store.RecoveredFromCorruption);
    }

    [Fact]
    public void Corrupt_save_and_bak_creates_new()
    {
        Directory.CreateDirectory(_dir);
        var store = new SaveStore(_dir);
        File.WriteAllText(store.SavePath, "xx");
        File.WriteAllText(store.BackupPath, "yy");

        var data = store.LoadOrCreate(Now);
        Assert.Null(data.Nickname);
        Assert.Equal(Now, data.BirthUtc);
    }

    [Fact]
    public void Empty_file_is_treated_as_corrupt()
    {
        Directory.CreateDirectory(_dir);
        var store = new SaveStore(_dir);
        File.WriteAllBytes(store.SavePath, Array.Empty<byte>());

        Assert.Null(store.LoadOrCreate(Now).Nickname);
    }

    [Fact]
    public void Corrupt_main_does_not_overwrite_good_bak_on_next_save()
    {
        var store = new SaveStore(_dir);
        store.Save(Sample("A"));
        store.Save(Sample("B"));
        File.WriteAllText(store.SavePath, "cassé");
        store.Save(Sample("C"));

        File.WriteAllText(store.SavePath, "re-cassé");
        Assert.Equal("A", store.LoadOrCreate(Now).Nickname);
    }

    [Fact]
    public void Save_never_leaves_partial_file()
    {
        var store = new SaveStore(_dir);
        store.Save(Sample());
        store.Save(Sample("Encore"));

        Assert.False(File.Exists(Path.Combine(_dir, "save.json.tmp")));
        Assert.Equal("Encore", store.LoadOrCreate(Now).Nickname);
    }
}

public sealed class SaveMigrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "colvert-mig-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Loads_v1_save()
    {
        Directory.CreateDirectory(_dir);
        const string v1 = """
        {
          "Version": 1,
          "Nickname": "Flo",
          "BirthUtc": "2026-12-14T12:00:00Z",
          "LastSeenUtc": "2026-12-14T13:00:00Z",
          "Needs": { "Satiety": 55, "Energy": 66, "Happiness": 77, "Fun": 44 },
          "DoNotDisturb": false
        }
        """;
        var store = new SaveStore(_dir);
        File.WriteAllText(store.SavePath, v1);

        var data = store.LoadOrCreate(DateTime.UtcNow);
        Assert.Equal("Flo", data.Nickname);
        Assert.Equal(new NeedsDto(55, 66, 77, 44), data.Needs);
        Assert.True(data.VoiceOn);
        Assert.Equal(0, data.FriendshipPoints);
        Assert.Empty(data.StoriesTold);
        Assert.Equal(SaveData.CurrentVersion, data.Version);
        Assert.False(store.RecoveredFromCorruption);
        Assert.Equal(1.0, data.SizeFactor);
        Assert.Equal(0.7, data.Volume);
        Assert.True(data.StartWithWindows);
        Assert.False(data.TeasingOn);
        Assert.Empty(data.Collection);
    }

    [Fact]
    public void Roundtrip_v2_fields()
    {
        var store = new SaveStore(_dir);
        var sulk = new DateTime(2026, 12, 14, 15, 0, 0, DateTimeKind.Utc);
        var data = SaveData.New(DateTime.UtcNow) with
        {
            FriendshipPoints = 123.5,
            Grudge = 30,
            StoriesTold = new Dictionary<int, DateTime> { [3] = sulk },
            VoiceOn = false,
            SulkUntilUtc = sulk,
        };
        store.Save(data);
        var back = store.LoadOrCreate(DateTime.UtcNow);

        Assert.Equal(123.5, back.FriendshipPoints);
        Assert.Equal(30, back.Grudge);
        Assert.Equal(sulk, back.StoriesTold[3]);
        Assert.False(back.VoiceOn);
        Assert.Equal(sulk, back.SulkUntilUtc);
    }
}

public sealed class SaveV3Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "colvert-v3-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Roundtrip_v3_fields()
    {
        var store = new SaveStore(_dir);
        store.Save(SaveData.New(DateTime.UtcNow) with
        {
            Collection = new Dictionary<string, int> { ["gland"] = 2 },
            CelebratedOccasions = new List<string> { "2027-01-01:NewYear" },
            SizeFactor = 1.25,
            Volume = 0.4,
            TeasingOn = true,
            StartWithWindows = false,
            UserBirthday = "14-03",
            NextLetter = 2,
        });
        var back = store.LoadOrCreate(DateTime.UtcNow);
        Assert.Equal(2, back.Collection["gland"]);
        Assert.Single(back.CelebratedOccasions);
        Assert.Equal(1.25, back.SizeFactor);
        Assert.Equal(0.4, back.Volume);
        Assert.True(back.TeasingOn);
        Assert.False(back.StartWithWindows);
        Assert.Equal("14-03", back.UserBirthday);
        Assert.Equal(2, back.NextLetter);
    }

    [Fact]
    public void Out_of_range_settings_are_repaired()
    {
        Directory.CreateDirectory(_dir);
        var store = new SaveStore(_dir);
        File.WriteAllText(store.SavePath, """
        { "Version": 3, "Needs": { "Satiety": 50, "Energy": 50, "Happiness": 50, "Fun": 50 }, "SizeFactor": 40, "Volume": -3 }
        """);
        var data = store.LoadOrCreate(DateTime.UtcNow);
        Assert.Equal(1.0, data.SizeFactor);
        Assert.Equal(0.7, data.Volume);
    }
}
