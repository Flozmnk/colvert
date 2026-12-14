using Colvert.App.Speech;
using Colvert.App.Win32;
using Colvert.Core.Attention;
using Colvert.Core.Behavior;
using Colvert.Core.Bond;
using Colvert.Core.Emotion;
using Colvert.Core.Geometry;
using Colvert.Core.Physics;
using Colvert.Core.Vitals;
using Colvert.Core.World;

namespace Colvert.App;

/// <summary>Étape 2 : caractère, parole, amitié, pot-de-colle, coin et bouderie.</summary>
public sealed partial class GameLoop
{
    private static readonly TimeSpan CornerDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SulkDuration = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(10);

    private CornerWindow? _corner;
    private bool _punishing;
    private DateTime _cornerUntilUtc;
    private DateTime _nextCornerMumbleUtc;
    private DateTime _sulkUntilUtc = DateTime.MinValue;

    private bool _glued;
    private (long Id, RectI Bounds)? _pesterWindow;
    private double? _pesterTargetX;
    private DateTime _pesterTargetSinceUtc;
    private string _pesterLine = "pester1";
    private DateTime _nextPesterUtc = DateTime.MinValue;
    private int _lastAttentionLevel;

    private DateTime _lastPettedLineUtc = DateTime.MinValue;
    private double _activeSeconds;
    private int _spontaneousCounter;
    private bool _away;
    private DateTime _nextSpontaneousJumpUtc = DateTime.UtcNow.AddMinutes(2);
    private bool _greetingPending;
    private bool _introDone;
    private StatsWindow? _stats;

    private bool IsSulking => _sulkUntilUtc > DateTime.UtcNow;

    // ---------------------------------------------------------------- accueil et premier lancement

    private void ScheduleGreeting()
    {
        _greetingPending = true;
        _introDone = !_firstLaunch;
    }

    private void Greet()
    {
        _greetingPending = false;
        if (_firstLaunch) StartIntro();
        else if (_longAbsence) _speech.Say("return_long");
    }

    private void StartIntro()
    {
        var picker = _speech.Picker;
        var intro = picker.Bank.Entries("intro");
        var before = intro.Take(3).SelectMany(e => e).Select(picker.Fill).ToList();
        _speech.SayLines(before, AskNickname);
    }

    private void AskNickname()
    {
        var window = new NicknameWindow();
        window.Submitted += name =>
        {
            _save = _save with { Nickname = string.IsNullOrWhiteSpace(name) ? null : name };
            Persist();
            var picker = _speech.Picker;
            var after = picker.Bank.Entries("intro").Skip(3).SelectMany(e => e).Select(picker.Fill).ToList();
            _speech.SayLines(after, () => _introDone = true);
        };
        window.Show();
    }

    // ---------------------------------------------------------------- amitié

    private void Bond(BondEvent e)
    {
        int before = _friendship.Level;
        _friendship.Apply(e, DateTime.UtcNow);
        if (_friendship.Level > before) LevelUp();
    }

    private void LevelUp()
    {
        _speech.Say("level_up");
        if (_body.Grounded && !_body.Held && !_glued && !_punishing)
        {
            double scale = ScaleAt(_body.X, _body.Y);
            _brain.Trigger(PetState.Jumping, 2);
            _pendingJump = (0, -450 * scale);
        }
    }

    // ---------------------------------------------------------------- parole

    private void SpeakOnClick()
    {
        if (_speech.Busy) return;
        if (CurrentMood() == Mood.Happy && _rng.NextDouble() < 0.35
            && _speech.Picker.NextStory(_storiesTold, DateTime.UtcNow) is { } story)
        {
            _speech.SayLines(story);
            return;
        }
        _speech.Say(_rng.NextDouble() < 0.3 ? "thoughts" : "click");
    }

    private void Spontaneous()
    {
        string? category = CurrentMood() switch
        {
            Mood.Hungry => "hungry",
            Mood.Sleepy => "sleepy",
            _ => _rng.NextDouble() < 0.25 ? "thoughts" : null,
        };
        if (category is not null) _speech.TrySpontaneous(category);
    }

    // ---------------------------------------------------------------- bouderie

    private void StartSulk(TimeSpan duration)
    {
        _sulkUntilUtc = DateTime.UtcNow + duration;
        _brain.Trigger(PetState.Sulking, duration.TotalSeconds);
        _save = _save with { SulkUntilUtc = _sulkUntilUtc };
    }

    private void RestoreSulk()
    {
        if (_save.SulkUntilUtc is { } until && until > DateTime.UtcNow)
            StartSulk(until - DateTime.UtcNow);
    }

    /// <summary>Premier soin pendant la bouderie : il pardonne.</summary>
    private void Reconcile()
    {
        if (!IsSulking) return;
        _sulkUntilUtc = DateTime.MinValue;
        if (_brain.Forced == PetState.Sulking) _brain.ClearTrigger();
        _save = _save with { SulkUntilUtc = null };
        _speech.Say("reconcile");
    }

    // ---------------------------------------------------------------- chaque seconde

    private void CharacterTick(TimeSpan idle, bool active)
    {
        var now = DateTime.UtcNow;

        if (_greetingPending && _body.Grounded && !_hidden) Greet();

        if (idle > AwayAfter) _away = true;
        else if (_away && idle < TimeSpan.FromSeconds(5))
        {
            _away = false;
            if (!_hidden && !_asleep && !_speech.Busy) _speech.Say("return");
        }

        if (active && !_hidden)
        {
            _activeSeconds += 1;
            if (_activeSeconds >= 600)
            {
                _activeSeconds -= 600;
                Bond(BondEvent.TimeTogether);
            }
        }

        if (_punishing)
        {
            if (now >= _cornerUntilUtc) EndCorner(early: false);
            else if (now >= _nextCornerMumbleUtc && !_speech.Busy)
            {
                _nextCornerMumbleUtc = now.AddSeconds(60);
                _speech.SayLines(new[] { "…" });
            }
        }

        if (_sulkUntilUtc != DateTime.MinValue && now >= _sulkUntilUtc)
        {
            _sulkUntilUtc = DateTime.MinValue;
            _save = _save with { SulkUntilUtc = null };
        }

        bool blocked = _hidden || _punishing || IsSulking || _asleep || !_introDone;
        _attention.Tick(new AttentionInput(_needs.Fun, active, blocked, now - _lastCareUtc, _grudge.PressureFactor),
            TimeSpan.FromSeconds(1));
        int level = _attention.Level;
        if (level != _lastAttentionLevel)
        {
            OnAttentionLevelChanged(level);
            _lastAttentionLevel = level;
        }
        if (level > 0) PesterTick(level, now);

        if (++_spontaneousCounter >= 60)
        {
            _spontaneousCounter = 0;
            if (level == 0 && !blocked) Spontaneous();
        }

        if (level == 0 && !blocked && now >= _nextSpontaneousJumpUtc)
        {
            _nextSpontaneousJumpUtc = now.AddSeconds(120 + _rng.NextDouble() * 120);
            if (_friendship.Has(Feature.JumpToWindows) && _rng.NextDouble() < 0.3 && _body.Grounded && !_body.Held
                && _brain.State is PetState.Idle or PetState.Walking or PetState.Sitting
                && _food is null && _ball is null)
                TryJumpToRandomWindow();
        }
    }

    // ---------------------------------------------------------------- pot-de-colle

    private void OnAttentionLevelChanged(int level)
    {
        if (level == 0)
        {
            ClearPester();
            Unglue(drop: true);
        }
        else if (level < 3)
        {
            Unglue(drop: true);
        }
        _nextPesterUtc = DateTime.UtcNow;
    }

    private void PesterTick(int level, DateTime now)
    {
        _pesterWindow = SystemState.ForegroundWindow(OwnWindows);
        if (_body.Held || _food is not null || _ball is not null || _brain.Forced is PetState.Eating) return;

        if (level >= 3 && _pesterWindow is not null && !_glued)
        {
            Glue();
            _nextPesterUtc = now;
        }
        if (_glued)
        {
            if (_pesterWindow is null) Unglue(drop: true);
            else
            {
                if (now >= _nextPesterUtc && !_speech.Busy)
                {
                    _speech.Say("pester3");
                    _nextPesterUtc = now.AddSeconds(25);
                }
                TryTease(now, ScaleAt(_body.X, _body.Y));
            }
            return;
        }

        if (_pesterTargetX is not null && now - _pesterTargetSinceUtc > TimeSpan.FromSeconds(20))
            ArriveAtPester();   // il n'y arrive pas (autre écran…) : il parle quand même

        if (now < _nextPesterUtc || _pesterTargetX is not null || !_body.Grounded) return;

        double scale = ScaleAt(_body.X, _body.Y);
        if (level >= 2 && _pesterWindow is { } w && _friendship.Has(Feature.JumpToWindows))
        {
            double center = (w.Bounds.Left + w.Bounds.Right) / 2.0;
            if (_body.StandingOn != w.Id)
            {
                if (TryJumpTo(w.Id, center, scale))
                {
                    _nextPesterUtc = now.AddSeconds(6);
                    return;
                }
            }
            else
            {
                SetPesterTarget(center, "pester2", now);
                _nextPesterUtc = now.AddSeconds(30);
                return;
            }
        }

        double targetX = _pesterWindow is { } f
            ? (f.Bounds.Left + f.Bounds.Right) / 2.0
            : MonitorOfPet is { } m ? (m.WorkArea.Left + m.WorkArea.Right) / 2.0 : _body.X;
        SetPesterTarget(targetX, level >= 2 ? "pester2" : "pester1", now);
        _nextPesterUtc = now.AddSeconds(level >= 2 ? 30 : 40);
    }

    private void SetPesterTarget(double x, string line, DateTime now)
    {
        _pesterTargetX = x;
        _pesterLine = line;
        _pesterTargetSinceUtc = now;
    }

    /// <summary>À chaque image : arrivé devant la fenêtre de Flo, il fait coucou et parle.</summary>
    private void UpdatePesterArrival(double scale)
    {
        if (_pesterTargetX is not { } tx || !_body.Grounded || _body.Held) return;
        if (Math.Abs(tx - _body.X) <= (BehaviorBrain.ReachDistance + 2) * scale) ArriveAtPester();
    }

    private void ArriveAtPester()
    {
        _pesterTargetX = null;
        if (_body.Grounded && !_punishing) _brain.Trigger(PetState.Waving, 3);
        _speech.Say(_pesterLine);
    }

    private void ClearPester() => _pesterTargetX = null;

    private void Glue()
    {
        _glued = true;
        _pesterTargetX = null;
        _body.Held = false;
        _body.Drop();
        _body.Vx = 0;
        _body.Vy = 0;
        _brain.Trigger(PetState.Glued, 3600);
    }

    private void Unglue(bool drop)
    {
        if (!_glued) return;
        _glued = false;
        if (_brain.Forced == PetState.Glued) _brain.ClearTrigger();
        _body.Vx = 0;
        _body.Vy = 0;
        if (drop) _body.Drop();
    }

    /// <summary>Collé à la vitre : il flotte au milieu de la fenêtre de Flo et suit un peu le curseur.</summary>
    private void UpdateGlue(double dt, double cx, double cy, double scale)
    {
        if (_pesterWindow is not { } w)
        {
            Unglue(drop: true);
            return;
        }
        var r = w.Bounds;
        double tx = (r.Left + r.Right) / 2.0;
        double ty = r.Top + r.Height * 0.5 + 55 * scale;
        tx += (cx - tx) * 0.15;
        ty += (cy - ty) * 0.15;
        double k = 1 - Math.Exp(-4 * dt);
        _body.X += (tx - _body.X) * k;
        _body.Y += (ty - _body.Y) * k;
    }

    // ---------------------------------------------------------------- sauts

    private bool TryJumpTo(long ownerId, double desiredX, double scale)
    {
        if (!_body.Grounded || _body.Held) return false;
        Platform? best = null;
        double bestX = 0;
        foreach (var p in _platforms)
        {
            if (p.OwnerId != ownerId || p.X2 - p.X1 < 80 * scale) continue;
            double x = Math.Clamp(desiredX, p.X1 + 30 * scale, p.X2 - 30 * scale);
            if (best is null || Math.Abs(x - desiredX) < Math.Abs(bestX - desiredX))
            {
                best = p;
                bestX = x;
            }
        }
        if (best is not { } target) return false;

        var plan = JumpPlanner.Plan(_body.X, _body.Y, bestX, target.Y,
            _jumpPhysics.Gravity * scale, 700 * scale, 60 * scale);
        if (plan is not { } v) return false;

        // Il s'accroupit d'abord (0,12 s), le saut part ensuite (voir LaunchPendingJump).
        _pendingJump = v;
        _body.Vx = 0;
        _brain.Trigger(PetState.Jumping, 3);
        return true;
    }

    private (double vx, double vy)? _pendingJump;

    private void LaunchPendingJump()
    {
        if (_pendingJump is not { } v) return;
        if (_brain.State != PetState.Jumping || _body.Held || _glued)
        {
            _pendingJump = null;
            return;
        }
        if (_brain.StateTime < 0.12 || !_body.Grounded) return;
        _pendingJump = null;
        _body.Vx = v.vx;
        _body.Vy = v.vy;
        _body.Drop();
    }

    private void TryJumpToRandomWindow()
    {
        double scale = ScaleAt(_body.X, _body.Y);
        var candidates = _platforms
            .Where(p => p.Kind == PlatformKind.WindowTop && p.OwnerId != _body.StandingOn
                        && p.X2 - p.X1 >= 120 * scale && Math.Abs(p.Y - _body.Y) < 600 * scale
                        && Math.Abs((p.X1 + p.X2) / 2.0 - _body.X) < 900 * scale)
            .ToList();
        if (candidates.Count == 0) return;
        var target = candidates[_rng.Next(candidates.Count)];
        double x = target.X1 + (target.X2 - target.X1) * (0.25 + 0.5 * _rng.NextDouble());
        TryJumpTo(target.OwnerId, x, scale);
    }

    // ---------------------------------------------------------------- le coin

    private void ShowCorner()
    {
        var m = Primary;
        if (m is null) return;
        if (_corner is null)
        {
            _corner = new CornerWindow();
            _corner.Show();
        }
        _corner.PlaceOn(m);
        _pet.EnsureTopmost();
    }

    private void HideCorner()
    {
        _corner?.Close();
        _corner = null;
    }

    private void HideCornerUnlessPunishing()
    {
        if (!_punishing) HideCorner();
    }

    private IReadOnlyList<Platform> PlatformsWithCorner(double scale)
    {
        if (!_punishing || _corner is null) return _platforms;
        var list = new List<Platform>(_platforms) { _corner.Floor(Primary?.Scale ?? scale) };
        return list;
    }

    /// <summary>Lâché dans le coin ?</summary>
    private bool TryPunishOnDrop()
    {
        if (_corner is null || _punishing) return false;
        double s = Primary?.Scale ?? 1;
        var b = _corner.Bounds;
        bool inside = Math.Abs(_body.X - _corner.CenterX) < 70 * s && _body.Y > b.Top - 90 * s && _body.Y < b.Bottom + 60 * s;
        if (!inside) return false;
        Punish();
        return true;
    }

    /// <summary>Menu « Au coin ! » : il y est déposé d'office.</summary>
    public void PunishNow()
    {
        if (_hidden || _punishing) return;
        ShowCorner();
        Punish();
    }

    private void Punish()
    {
        var now = DateTime.UtcNow;
        _body.Held = false;
        Unglue(drop: false);
        ClearPester();
        _needs.Happiness -= 20;
        _needs.Clamp();
        Bond(BondEvent.Punish);
        _grudge.Punish();
        _attention.Reset();
        _sulkUntilUtc = DateTime.MinValue;

        _punishing = true;
        _cornerUntilUtc = now + CornerDuration;
        _nextCornerMumbleUtc = now.AddSeconds(60);
        _brain.Trigger(PetState.Cornered, CornerDuration.TotalSeconds + 5);
        PlaceInCorner();
        _speech.Say("corner");
    }

    private void PlaceInCorner()
    {
        var m = Primary;
        if (_corner is null || m is null) return;
        _corner.PlaceOn(m);
        var floor = _corner.Floor(m.Scale);
        _body.X = _corner.CenterX;
        _body.Y = floor.Y;
        _body.Vx = 0;
        _body.Vy = 0;
        _body.Grounded = true;
        _body.StandingOn = CornerWindow.PlatformId;
        _body.AnchorDx = _body.X - floor.OwnerLeft;
        _pet.EnsureTopmost();
    }

    private void EndCorner(bool early)
    {
        if (!_punishing) return;
        _punishing = false;
        HideCorner();
        if (_brain.Forced == PetState.Cornered) _brain.ClearTrigger();
        if (_body.StandingOn == CornerWindow.PlatformId) _body.Drop();
        StartSulk(SulkDuration);
        if (!early) _speech.Say("sulk");
    }

    // ---------------------------------------------------------------- fiche

    public void ShowStats()
    {
        if (_stats is { IsLoaded: true })
        {
            _stats.Activate();
            return;
        }
        _stats = new StatsWindow(_skin, () => _needs, () => _friendship, () => _save.Collection, _save.BirthUtc);
        _stats.Closed += (_, _) => _stats = null;
        _stats.Show();
        _stats.Activate();
    }
}
