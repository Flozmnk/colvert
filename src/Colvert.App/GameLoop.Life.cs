using Colvert.App.Props;
using Colvert.App.Win32;
using Colvert.Core.Behavior;
using Colvert.Core.Bond;
using Colvert.Core.Life;
using Colvert.Core.Physics;

namespace Colvert.App;

/// <summary>Étape 3 : la vie quotidienne (heure, sommeil, musique, cadeaux, lettres, fêtes), le mode taquin et les réglages.</summary>
public sealed partial class GameLoop
{
    private DateTime _awakeUntilUtc = DateTime.MinValue;
    private TimeSpan _idle;
    private int _typingStreak;
    private int _habitCounter;
    private int _giftCounter;
    private DateTime _nextDanceUtc = DateTime.MinValue;
    private DateTime _nextMusicLineUtc = DateTime.MinValue;
    private DateTime _lastTeaseUtc = DateTime.MinValue;
    private readonly Dictionary<long, double> _teased = new();
    private GiftProp? _gift;
    private LetterWindow? _letter;
    private SettingsWindow? _settingsWindow;

    private static bool IsNightNow => Clock.IsNightSleep(DateTime.Now);

    // ---------------------------------------------------------------- sommeil

    private bool CanFallAsleep => _introDone && !_punishing && !_glued && !_body.Held && _food is null && _ball is null;

    private void UpdateSleep()
    {
        bool night = IsNightNow && DateTime.UtcNow >= _awakeUntilUtc;
        if (!_asleep && (_needs.Energy < SleepEnergy || night) && CanFallAsleep) _asleep = true;
        else if (_asleep && !night && _needs.Energy >= WakeEnergy) _asleep = false;
    }

    /// <summary>Réveillé (attrapé ou cliqué). La nuit, il est grognon et se rendort au bout de 2 minutes.</summary>
    private void WakeUp()
    {
        _asleep = false;
        if (IsNightNow)
        {
            _awakeUntilUtc = DateTime.UtcNow.AddMinutes(2);
            _brain.Trigger(PetState.Grumpy, 3);
        }
        _speech.Say("woken");
    }

    // ---------------------------------------------------------------- chaque seconde

    private void LifeTick(TimeSpan idle, bool active)
    {
        var now = DateTime.UtcNow;
        var local = DateTime.Now;
        bool blocked = _hidden || _punishing || IsSulking || !_introDone;
        bool free = !blocked && active && !_asleep && !_speech.Busy;

        if (free)
        {
            var key = Clock.PeriodKey(local);
            if (_save.LastGreetingKey != key)
            {
                _save = _save with { LastGreetingKey = key };
                var period = Clock.PeriodOf(local);
                if (!(period == DayPeriod.Night && Clock.IsNightSleep(local)))
                    _speech.Say(Clock.Category(period));
            }
        }
        if (free && !_speech.Busy) CelebrateOccasions(local);

        _typingStreak = idle < TimeSpan.FromSeconds(1.5) ? _typingStreak + 1 : 0;

        if (++_habitCounter >= 5)
        {
            _habitCounter = 0;
            CheckHabits(blocked, now, local);
        }

        if (++_giftCounter >= 60)
        {
            _giftCounter = 0;
            if (!blocked && active && !_asleep)
            {
                TryGift(now);
                TryLetter(now);
            }
        }
    }

    private void CheckHabits(bool blocked, DateTime now, DateTime local)
    {
        if (blocked || _asleep) return;
        bool music = Habits.IsMusic(SystemState.ForegroundProcessName(), SystemState.ForegroundTitle());

        if (music && _friendship.Has(Feature.Dance) && _body.Grounded && !_body.Held && _brain.Forced is null
            && _brain.State is PetState.Idle or PetState.Sitting or PetState.Walking
            && _attention.Level == 0 && _food is null && _ball is null && now >= _nextDanceUtc && _rng.NextDouble() < 0.35)
        {
            _brain.Trigger(PetState.Dancing, 12 + _rng.NextDouble() * 10);
            _nextDanceUtc = now.AddMinutes(2);
            if (now >= _nextMusicLineUtc && !_speech.Busy)
            {
                _speech.Say("music");
                _nextMusicLineUtc = now.AddMinutes(10);
            }
        }

        if (!music && _typingStreak >= 45 && _rng.NextDouble() < 0.2) _speech.TrySpontaneous("typing");
        if (Clock.IsBedtime(local) && _rng.NextDouble() < 0.05) _speech.TrySpontaneous("sleepy");
    }

    // ---------------------------------------------------------------- fêtes

    private void CelebrateOccasions(DateTime local)
    {
        var today = DateOnly.FromDateTime(local);
        var petBirth = DateOnly.FromDateTime(_save.BirthUtc.ToLocalTime());
        foreach (var o in Occasions.For(today, Occasions.ParseDayMonth(_save.UserBirthday), petBirth))
        {
            string key = o == Occasion.Winter ? $"{today:yyyy}-s{today.DayOfYear / 7}:Winter" : $"{today:yyyy-MM-dd}:{o}";
            if (_save.CelebratedOccasions.Contains(key)) continue;

            var done = new List<string>(_save.CelebratedOccasions) { key };
            if (done.Count > 40) done.RemoveRange(0, done.Count - 40);
            _save = _save with { CelebratedOccasions = done };
            _speech.Say(Occasions.Category(o));
            if (o != Occasion.Winter && _body.Grounded && !_body.Held && !_glued) _brain.Trigger(PetState.Dancing, 10);
            return;   // une fête à la fois
        }
    }

    // ---------------------------------------------------------------- cadeaux et lettres

    private void TryGift(DateTime now, bool force = false)
    {
        if (_gift is not null || _food is not null || _ball is not null || _glued) return;
        if (!force && (!_body.Grounded || !Gifts.ShouldGiveGift(_save.LastGiftUtc, now, _friendship.Level, _rng.NextDouble()))) return;

        double scale = ScaleAt(_body.X, _body.Y);
        _save = _save with { LastGiftUtc = now };
        _gift = new GiftProp();
        _gift.Body.X = _body.X + (_rng.NextDouble() < 0.5 ? -1 : 1) * 55 * scale;
        _gift.Body.Y = _body.Y - 70 * scale;
        _gift.Opened += OpenGift;
        _gift.Show();
        _speech.Say("gift");
    }

    private void UpdateGift(double dt)
    {
        if (_gift is null) return;
        PhysicsEngine.Step(_gift.Body, _platforms, _world.Monitors, GiftProp.Physics, dt);
        _gift.Place();
    }

    private void OpenGift()
    {
        if (_gift is null) return;
        var item = Gifts.Pick(_save.Collection, _rng);
        var collection = new Dictionary<string, int>(_save.Collection);
        collection[item.Id] = collection.GetValueOrDefault(item.Id) + 1;
        _save = _save with { Collection = collection };
        Persist();
        _gift.Close();
        _gift = null;
        _speech.SayLines(new[] { $"{item.Name} !", item.Note });
    }

    private void TryLetter(DateTime now, bool force = false)
    {
        if (_letter is { IsLoaded: true }) return;
        if (!force && (_speech.Busy || !Gifts.ShouldWriteLetter(_save.LastLetterUtc, now, _friendship.Level, _rng.NextDouble()))) return;
        var letters = _speech.Picker.Bank.Letters;
        if (letters.Count == 0) return;

        var text = _speech.Picker.Fill(letters[_save.NextLetter % letters.Count]);
        _save = _save with { LastLetterUtc = now, NextLetter = _save.NextLetter + 1 };
        Persist();
        _letter = new LetterWindow(text);
        _letter.Closed += (_, _) => _letter = null;
        _letter.Show();
    }

    // ---------------------------------------------------------------- mode taquin

    private void TryTease(DateTime now, double scale)
    {
        if (_pesterWindow is not { } w) return;
        double pushed = _teased.GetValueOrDefault(w.Id);
        if (!Habits.CanTease(_save.TeasingOn, _friendship.Level, _attention.Level, _idle, _lastTeaseUtc, now,
                SystemState.IsMaximized(w.Id), pushed)) return;
        double center = (w.Bounds.Left + w.Bounds.Right) / 2.0;
        int dx = (int)Math.Round(Habits.TeaseStep * scale) * (center >= _body.X ? 1 : -1);
        if (SystemState.NudgeWindow(w.Id, dx))
        {
            _teased[w.Id] = pushed + Habits.TeaseStep;
            _lastTeaseUtc = now;
        }
    }

    // ---------------------------------------------------------------- réglages

    public void ShowSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        var current = new Settings(_save.Nickname, _save.UserBirthday, _save.SizeFactor, _voice.Enabled, _save.Volume,
            _save.TeasingOn, _save.StartWithWindows);
        _settingsWindow = new SettingsWindow(current, _friendship.Level);
        _settingsWindow.Saved += ApplySettings;
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ApplySettings(Settings s)
    {
        _save = _save with
        {
            Nickname = s.Nickname,
            UserBirthday = s.UserBirthday,
            SizeFactor = s.SizeFactor,
            VoiceOn = s.VoiceOn,
            Volume = s.Volume,
            TeasingOn = s.TeasingOn,
            StartWithWindows = s.StartWithWindows,
        };
        ApplySavedSettings();
        Persist();
        VoiceChanged?.Invoke();
    }

    private void ApplySavedSettings()
    {
        _voice.Enabled = _save.VoiceOn;
        _speech.Volume = _save.Volume;
        _pet.SizeFactor = _save.SizeFactor;
        _pet.ResetPose();
        StartupRegistry.Apply(_save.StartWithWindows);
    }
}
