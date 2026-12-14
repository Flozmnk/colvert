using Colvert.App.Props;
using Colvert.Core.Behavior;
using Colvert.Core.Life;

namespace Colvert.App;

/// <summary>Mode test (menu caché : Maj + clic droit) pour essayer tout de suite ce qui demande normalement des jours.</summary>
public sealed partial class GameLoop
{
    public void TestSetHearts(int level)
    {
        _friendship.SetPoints(Core.Bond.Friendship.Thresholds[Math.Clamp(level, 1, 10) - 1]);
        Persist();
        _speech.Say("level_up");
    }

    public void TestPester(int level)
    {
        if (_hidden) return;
        if (_asleep) _asleep = false;
        _awakeUntilUtc = DateTime.UtcNow.AddMinutes(30);
        _needs.Fun = 20;
        _lastCareUtc = DateTime.MinValue;
        _sulkUntilUtc = DateTime.MinValue;
        if (_brain.Forced is PetState.Sulking) _brain.ClearTrigger();
        _introDone = true;
        _attention.ForceLevel(level);
        _nextPesterUtc = DateTime.UtcNow;
    }

    public void TestGift()
    {
        if (_hidden || _gift is not null) return;
        _save = _save with { LastGiftUtc = DateTime.MinValue };
        var level = _friendship.Level;
        if (level < 4) _friendship.SetPoints(Core.Bond.Friendship.Thresholds[3]);
        for (int i = 0; i < 500 && _gift is null; i++) TryGift(DateTime.UtcNow);
    }

    public void TestLetter()
    {
        if (_hidden) return;
        _save = _save with { LastLetterUtc = DateTime.MinValue };
        if (_friendship.Level < 6) _friendship.SetPoints(Core.Bond.Friendship.Thresholds[5]);
        for (int i = 0; i < 2000 && _letter is null; i++) TryLetter(DateTime.UtcNow);
    }

    public void TestDance()
    {
        if (_hidden || !_body.Grounded) return;
        _brain.Trigger(PetState.Dancing, 15);
        _speech.Say("music");
    }

    public void TestBirthday()
    {
        if (_hidden) return;
        _speech.Say("birthday_user");
        if (_body.Grounded) _brain.Trigger(PetState.Dancing, 10);
    }

    public void TestSleep()
    {
        if (_asleep) WakeUp();
        else
        {
            _asleep = true;
            _needs.Energy = Math.Min(_needs.Energy, 19);
        }
    }

    public void TestStory()
    {
        if (_hidden) return;
        _storiesTold.Clear();
        if (_speech.Picker.NextStory(_storiesTold, DateTime.UtcNow) is { } story) _speech.SayLines(story);
    }
}
