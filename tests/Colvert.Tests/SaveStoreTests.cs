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
