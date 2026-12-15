using Colvert.App.Props;
using Colvert.App.Win32;
using Colvert.Core.Behavior;
using Colvert.Core.Bond;
using Colvert.Core.Geometry;
using Colvert.Core.Physics;
using Colvert.Core.Play;
using Colvert.Core.Vitals;
using Colvert.Core.World;

namespace Colvert.App;

/// <summary>Les jeux : friandise tenue au-dessus de lui, « va chercher », chatouilles, cache-cache,
/// chute qui fait aïe, escalade des fenêtres, et sa place devant ou derrière les fenêtres.</summary>
public sealed partial class GameLoop
{
    private readonly PlaySession _play = new();
    private bool _fetchPending;
    private bool _waitingForThrow;
    private double _carrySeconds;
    private DateTime _lastBallLineUtc = DateTime.MinValue;
    private DateTime _tiredSinceUtc = DateTime.MinValue;

    private DateTime _lastFoodTeaseUtc = DateTime.MinValue;
    private double _sinceCatchJump = 10;
    private DateTime _lastTickleLineUtc = DateTime.MinValue;

    private enum HidePhase { None, Going, Vanished, Hidden }
    private HidePhase _hidePhase;
    private HideSpot _hideSpot;
    private DateTime _hidePhaseSinceUtc;
    private DateTime _hideStartUtc;
    private DateTime _nextHintUtc;

    private enum ClimbPhase { None, Approach, Up }
    private ClimbPhase _climbPhase;
    private ClimbRoute _climb;
    private DateTime _climbSinceUtc;
    private DateTime _nextClimbUtc = DateTime.UtcNow.AddMinutes(1.5);

    private ZLayer _layer = ZLayer.Front;
    private DateTime _curiousUntilUtc = DateTime.MinValue;
    private DateTime _nextCuriousUtc = DateTime.UtcNow.AddMinutes(1);

    private double Size => ScaleAt(_body.X, _body.Y) * _save.SizeFactor;

    // ---------------------------------------------------------------- friandise dans la main

    public void Feed(FoodKind kind)
    {
        if (_hidden || _food is not null || _punishing) return;
        RemoveBall();
        EndHide(quiet: true);
        EndClimb(fall: true);
        Unglue(drop: true);
        _food = new FoodProp(kind);
        _food.Cancelled += RemoveFood;
        _food.TakeInHand();
        _food.Show();
        _food.FollowCursor(0);
        ClearPester();
    }

    private void UpdateFood(double dt)
    {
        if (_food is null) return;
        _sinceCatchJump += dt;

        if (_food.InHand)
        {
            _food.FollowCursor(dt);
            if (_food.InHandSeconds > 60) _food.Release();   // il fatigue d'attendre : elle tombe
            else
            {
                TryCatchFood();
                return;
            }
        }

        var r = PhysicsEngine.Step(_food.Body, _platforms, _world.Monitors, FoodProp.Physics, dt);
        if (_food.Body.Grounded) _food.Landed = true;
        if (r.Rescued) _food.Landed = false;
        _food.Place();

        double scale = ScaleAt(_body.X, _body.Y);
        bool close = Math.Abs(_food.Body.X - _body.X) <= (BehaviorBrain.ReachDistance + 2) * scale
                     && Math.Abs(_food.Body.Y - _body.Y) <= 30 * scale;
        if (_food.Landed && close && _body.Grounded && _brain.State != PetState.Eating && !_asleep)
            EatFood(caught: false);
    }

    /// <summary>Flo tient la friandise : il se met dessous et saute pour l'attraper.</summary>
    private void TryCatchFood()
    {
        if (_food is null || _asleep || _body.Held || _glued || _punishing) return;
        double size = Size;
        double foodCenterY = _food.Body.Y - 18 * size;

        // En l'air : il l'attrape s'il passe assez près avec le bec.
        if (!_body.Grounded)
        {
            double headY = _body.Y - 85 * size;
            if (Math.Abs(_food.Body.X - _body.X) < 45 * size && Math.Abs(foodCenterY - headY) < 45 * size)
                EatFood(caught: true);
            return;
        }

        if (_brain.State is PetState.Jumping or PetState.Eating or PetState.Ouch || _pendingJump is not null) return;
        switch (CatchPlanner.Judge(_body.X, _body.Y, _food.Body.X, foodCenterY, size))
        {
            case CatchPlanner.Verdict.InReach:
                EatFood(caught: true);
                break;
            case CatchPlanner.Verdict.CanJump when _sinceCatchJump > 0.9:
                _sinceCatchJump = 0;
                _pendingJump = (0, CatchPlanner.JumpSpeed(_body.Y, foodCenterY, _jumpPhysics.Gravity, size));
                _body.Vx = 0;
                _brain.Trigger(PetState.Jumping, 3);
                break;
            case CatchPlanner.Verdict.TooHigh when DateTime.UtcNow - _lastFoodTeaseUtc > TimeSpan.FromSeconds(12) && !_speech.Busy:
                _lastFoodTeaseUtc = DateTime.UtcNow;
                _speech.Say("food_tease");
                break;
        }
    }

    private void EatFood(bool caught)
    {
        if (_food is null) return;
        var kind = _food.Kind;
        RemoveFood();
        _brain.Trigger(PetState.Eating, 2);
        NeedsEngine.Feed(_needs, kind);
        Bond(BondEvent.Feed);
        _speech.Say(caught && _rng.NextDouble() < 0.6 ? "food_catch" : kind switch
        {
            FoodKind.Cookie => "fed_cookie",
            FoodKind.Cake => "fed_cake",
            _ => "fed_apple",
        });
        MarkCared();
    }

    // ---------------------------------------------------------------- balle : va chercher

    public void StartBall()
    {
        if (_hidden || _punishing) return;
        RemoveBall();
        RemoveFood();
        EndHide(quiet: true);
        EndClimb(fall: true);
        Unglue(drop: true);
        _ballKicks = 0;
        _fetchPending = false;
        _waitingForThrow = false;
        _ball = new BallProp();
        _ball.RightClicked += RemoveBall;
        _ball.Thrown += () =>
        {
            _fetchPending = true;
            _waitingForThrow = false;
        };
        _ball.StartInHand();
        _ball.Show();
        _ball.Place();
        _play.Start(DateTime.UtcNow);
        if (!_play.Tired) _speech.Say("ball");
        MarkCared();
    }

    /// <summary>Où il veut aller à cause de la balle (null : il la laisse tranquille).</summary>
    private double? BallTarget(double cx)
    {
        if (_ball is null || _play.Tired || _asleep) return null;
        if (_ball.Carried)
        {
            // Il rapporte la balle vers la souris (sans quitter ce sur quoi il marche).
            var (x1, x2) = SupportBounds();
            double margin = 30 * Size;
            return Math.Clamp(cx, x1 + margin, Math.Max(x1 + margin, x2 - margin));
        }
        if (_ball.Body.Held || _waitingForThrow) return null;   // il attend que Flo la lance
        return _ball.Body.X;
    }

    private void UpdateBall(double dt, double scale, double cx)
    {
        if (_ball is null) return;
        var now = DateTime.UtcNow;
        _play.Tick(now, _needs.Energy);
        if (_play.JustGotTired)
        {
            _tiredSinceUtc = now;
            DropCarriedBall();
            _speech.Say("ball_tired");
            if (_body.Grounded) _brain.Trigger(PetState.Sitting, 8);
        }

        if (_ball.Carried)
        {
            _carrySeconds += dt;
            double size = Size;
            _ball.Body.X = _body.X + _brain.Facing * 22 * size;
            _ball.Body.Y = _body.Y - 48 * size;
            _ball.Place();
            bool arrived = Math.Abs(cx - _body.X) < 90 * size || _carrySeconds > 10
                           || BallTarget(cx) is { } t && Math.Abs(t - _body.X) <= (BehaviorBrain.ReachDistance + 2) * scale;
            if (arrived && _body.Grounded)
            {
                DropCarriedBall();
                _waitingForThrow = true;
                _play.RegisterFetch(now);
                NeedsEngine.Play(_needs);
                Bond(BondEvent.BallKick);
                if (!_play.Tired && now - _lastBallLineUtc > TimeSpan.FromSeconds(15) && !_speech.Busy)
                {
                    _lastBallLineUtc = now;
                    _speech.Say("ball_again");
                }
                _brain.Trigger(PetState.Waving, 1.2);
                MarkCared();
            }
            return;
        }

        _ball.Tick(dt, _platforms, _world.Monitors);

        bool close = Math.Abs(_ball.Body.X - _body.X) <= 30 * scale && Math.Abs(_ball.Body.Y - _body.Y) <= 40 * scale;
        if (close && !_ball.Body.Held && !_waitingForThrow && _body.Grounded && !_asleep && !_play.Tired)
        {
            if (_fetchPending && _ball.Body.Grounded)
            {
                // Il la prend dans son bec pour la rapporter.
                _fetchPending = false;
                _ball.Carried = true;
                _carrySeconds = 0;
            }
            else if (!_fetchPending)
            {
                double dir = _ball.Body.X >= _body.X ? 1 : -1;
                _ball.Kick(dir * (400 + _rng.NextDouble() * 400) * scale, -(400 + _rng.NextDouble() * 300) * scale);
                _play.RegisterKick(now);
                if (_ballKicks < 5)
                {
                    _ballKicks++;
                    NeedsEngine.BallKick(_needs);
                    Bond(BondEvent.BallKick);
                }
                MarkCared();
            }
        }

        // Fatigué et plus personne ne joue : il la range.
        if (_play.Tired && _ball.IdleSeconds > 30 && now - _tiredSinceUtc > TimeSpan.FromSeconds(30)) RemoveBall();
        else if (_ball is not null && _ball.IdleSeconds > 90) RemoveBall();
    }

    private void DropCarriedBall()
    {
        if (_ball is not { Carried: true }) return;
        _ball.Carried = false;
        _ball.Kick(_brain.Facing * 60 * Size, -150 * Size);
    }

    // ---------------------------------------------------------------- chatouilles

    private void Tickle()
    {
        _brain.Trigger(PetState.Tickled, 1.8);
        NeedsEngine.Tickle(_needs);
        Bond(BondEvent.Pet);
        if (DateTime.UtcNow - _lastTickleLineUtc > TimeSpan.FromSeconds(20) && !_speech.Busy)
        {
            _lastTickleLineUtc = DateTime.UtcNow;
            _speech.Say("tickle");
        }
        MarkCared();
    }

    // ---------------------------------------------------------------- aïe

    private void HardLanding()
    {
        _brain.Trigger(PetState.Ouch, 2.6);
        _needs.Happiness -= 2;
        _needs.Clamp();
        if (_rng.NextDouble() < 0.75) _speech.Say("ouch");
    }

    // ---------------------------------------------------------------- cache-cache

    public bool IsPlayingHide => _hidePhase != HidePhase.None;

    public void StartHideAndSeek()
    {
        if (_hidden || _punishing || _hidePhase != HidePhase.None) return;
        if (_asleep) WakeUp();
        RemoveFood();
        RemoveBall();
        EndClimb(fall: true);
        Unglue(drop: true);
        ClearPester();
        _introDone = true;
        _hidePhase = HidePhase.Going;
        _hidePhaseSinceUtc = DateTime.UtcNow;
        _hideStartUtc = DateTime.UtcNow;
        _speech.Say("hide_start");
        if (_body.Grounded) _brain.Trigger(PetState.Waving, 2.5);
        MarkCared();
    }

    /// <summary>Chaque image pendant le cache-cache. Vrai : c'est le jeu qui place Colvert (pas de physique).</summary>
    private bool UpdateHide()
    {
        if (_hidePhase == HidePhase.None) return false;
        var now = DateTime.UtcNow;
        double since = (now - _hidePhaseSinceUtc).TotalSeconds;
        switch (_hidePhase)
        {
            case HidePhase.Going:
                if (since < 2.8) return false;
                _speech.Stop();
                _pet.Hide();
                _hidePhase = HidePhase.Vanished;
                _hidePhaseSinceUtc = now;
                return true;
            case HidePhase.Vanished:
                if (since < 1.5) return true;
                if (MonitorOfPet is not { } m)
                {
                    EndHide(quiet: true);
                    return false;
                }
                _hideSpot = PickHideSpot(m);
                _body.Drop();
                _body.Vx = _body.Vy = 0;
                _body.X = _hideSpot.X;
                _body.Y = _hideSpot.Y;
                _brain.Face(_hideSpot.Facing);
                _brain.Trigger(PetState.Hiding, 3600);
                _pet.Shrink = HideAndSeek.Shrink;
                _pet.Show();
                _hidePhase = HidePhase.Hidden;
                _hidePhaseSinceUtc = now;
                _nextHintUtc = now + HideAndSeek.HintEvery;
                return true;
            case HidePhase.Hidden:
                _body.X = _hideSpot.X;
                _body.Y = _hideSpot.Y;
                if (now - _hideStartUtc > HideAndSeek.GiveUp)
                {
                    EndHide(quiet: true);
                    _speech.Say("hide_timeout");
                    return false;
                }
                if (now >= _nextHintUtc && !_speech.Busy)
                {
                    _nextHintUtc = now + HideAndSeek.HintEvery;
                    _speech.Say("hide_hint");
                }
                return true;
        }
        return false;
    }

    private HideSpot PickHideSpot(MonitorInfo m)
    {
        double size = m.Scale * _save.SizeFactor;
        for (int i = 0; i < 6; i++)
        {
            var s = HideAndSeek.PickSpot(m, _rng, size);
            if (s.Edge == HideEdge.Bottom) return s;
            // Pas sur un bord qui touche un autre écran : on le verrait en entier sur l'écran voisin.
            double outside = s.Edge == HideEdge.Left ? s.X - 60 * size : s.X + 60 * size;
            if (!_world.Monitors.Any(o => o != m && o.Bounds.Contains(outside, s.Y - 50 * size))) return s;
        }
        return new HideSpot((m.WorkArea.Left + m.WorkArea.Right) / 2.0,
            m.WorkArea.Bottom + (1 - HideAndSeek.Visible) * 100 * size * HideAndSeek.Shrink, 1, HideEdge.Bottom);
    }

    /// <summary>Clic sur lui pendant qu'il se cache : trouvé !</summary>
    private bool TryFindHiding(bool reappear = true)
    {
        if (_hidePhase != HidePhase.Hidden) return false;
        EndHide(quiet: true, reappear);
        _speech.Say("hide_found");
        NeedsEngine.Play(_needs, fun: 15, energy: 2);
        Bond(BondEvent.BallKick);
        Bond(BondEvent.BallKick);
        Bond(BondEvent.BallKick);
        _brain.Trigger(PetState.Tickled, 1.5);
        MarkCared();
        return true;
    }

    private void EndHide(bool quiet, bool reappear = true)
    {
        if (_hidePhase == HidePhase.None) return;
        var phase = _hidePhase;
        _hidePhase = HidePhase.None;
        _pet.Shrink = 1;
        if (_brain.Forced is PetState.Hiding) _brain.ClearTrigger();
        if (phase is HidePhase.Vanished or HidePhase.Hidden)
        {
            if (reappear || phase == HidePhase.Vanished) Reappear();
            _pet.Show();
        }
        if (!quiet) _speech.Stop();
    }

    // ---------------------------------------------------------------- escalade

    private bool TryStartClimb()
    {
        if (!_body.Grounded || _body.Held || _glued) return false;
        double size = Size;
        var route = ClimbPlanner.Find(_body.X, _body.Y, _world.Windows, _platforms, size, _rng);
        if (route is not { } r) return false;
        _climb = r;
        _climbPhase = ClimbPhase.Approach;
        _climbSinceUtc = DateTime.UtcNow;
        return true;
    }

    private double ClimbFootX(RectI bounds) =>
        (_climb.Side < 0 ? bounds.Left : bounds.Right) + _climb.Side * 22 * Size;

    private RectI? ClimbWindowBounds() => _world.Windows.FirstOrDefault(w => w.Id == _climb.WindowId)?.Bounds;

    /// <summary>X où il doit marcher pour commencer à grimper (null : pas d'escalade en cours).</summary>
    private double? ClimbTarget()
    {
        if (_climbPhase != ClimbPhase.Approach) return null;
        if (ClimbWindowBounds() is not { } b || DateTime.UtcNow - _climbSinceUtc > TimeSpan.FromSeconds(40))
        {
            EndClimb(fall: false);
            return null;
        }
        return ClimbFootX(b);
    }

    private void UpdateClimbApproach(double scale)
    {
        if (_climbPhase != ClimbPhase.Approach || !_body.Grounded || ClimbWindowBounds() is not { } b) return;
        if (Math.Abs(ClimbFootX(b) - _body.X) > (BehaviorBrain.ReachDistance + 2) * scale) return;
        _climbPhase = ClimbPhase.Up;
        _body.Drop();
        _body.Vx = _body.Vy = 0;
        _brain.Face(-_climb.Side);
        _brain.Trigger(PetState.Climbing, 60);
    }

    /// <summary>Chaque image pendant qu'il grimpe. Vrai : c'est l'escalade qui place Colvert.</summary>
    private bool UpdateClimbUp(double dt)
    {
        if (_climbPhase != ClimbPhase.Up) return false;
        if (ClimbWindowBounds() is not { } b || _brain.State != PetState.Climbing)
        {
            EndClimb(fall: true);   // la fenêtre a bougé ou disparu : il lâche prise
            return false;
        }
        double size = Size;
        _body.X = ClimbFootX(b);
        _body.Y -= ClimbPlanner.ClimbSpeed * size * dt;
        if (_body.Y > b.Top + 4 * size) return true;

        // Arrivé en haut : il se hisse et s'installe pour regarder la vue.
        double land = (_climb.Side < 0 ? b.Left : b.Right) - _climb.Side * 40 * size;
        bool topFree = _platforms.Any(p => p.OwnerId == _climb.WindowId && p.ContainsX(land));
        _climbPhase = ClimbPhase.None;
        _brain.ClearTrigger();
        if (!topFree)
        {
            _body.Drop();
            return false;
        }
        _body.X = land;
        _body.Y = b.Top;
        _body.Vx = _body.Vy = 0;
        _body.Grounded = true;
        _body.StandingOn = _climb.WindowId;
        _body.AnchorDx = _body.X - b.Left;
        _sinceLanding = 0;
        _brain.Face(_climb.Side);
        _brain.Trigger(PetState.Sitting, 12);
        if (_rng.NextDouble() < 0.8) _speech.Say("view");
        NeedsEngine.Play(_needs, fun: 6, energy: 4);
        return true;
    }

    private void EndClimb(bool fall)
    {
        if (_climbPhase == ClimbPhase.None) return;
        bool wasUp = _climbPhase == ClimbPhase.Up;
        _climbPhase = ClimbPhase.None;
        if (_brain.Forced is PetState.Climbing) _brain.ClearTrigger();
        if (wasUp && fall) _body.Drop();
    }

    // ---------------------------------------------------------------- toutes les secondes

    private void PlayTick(bool blocked, int attentionLevel)
    {
        var now = DateTime.UtcNow;
        if (attentionLevel > 0 || blocked)
        {
            if (_climbPhase == ClimbPhase.Approach) EndClimb(fall: false);
        }
        else if (now >= _nextClimbUtc)
        {
            _nextClimbUtc = now.AddSeconds(150 + _rng.NextDouble() * 180);
            if (_rng.NextDouble() < 0.5 && _needs.Energy > 35 && !IsNightNow && _food is null && _ball is null
                && _hidePhase == HidePhase.None && _brain.State is PetState.Idle or PetState.Walking or PetState.Sitting)
                TryStartClimb();
        }

        // Caché derrière une fenêtre, il vient parfois voir ce que fait Flo.
        if (!blocked && _layer != ZLayer.Front && now >= _nextCuriousUtc && IsCovered())
        {
            _nextCuriousUtc = now.AddSeconds(20);
            if (_rng.NextDouble() < 0.1)
            {
                _nextCuriousUtc = now.AddMinutes(3);
                _curiousUntilUtc = now.AddSeconds(25);
                if (!_speech.Busy) _speech.Say("curious");
            }
        }
    }

    // ---------------------------------------------------------------- devant ou derrière les fenêtres

    private void ApplyZ()
    {
        if (_hidden) return;
        var now = DateTime.UtcNow;
        var ctx = new ZContext(
            Interacting: _body.Held || _pet.IsDragging || _food is not null || _ball is not null || _glued
                         || _hidePhase != HidePhase.None || _brain.State is PetState.Petted or PetState.Tickled,
            WantsAttention: _attention.Level > 0 || _pesterTargetX is not null,
            Curious: now < _curiousUntilUtc,
            Punished: _punishing,
            Talking: _speech.Busy,
            StandingOnWindow: _body.StandingOn is > 0 ? _body.StandingOn : null,
            Airborne: !_body.Grounded);
        _layer = ZPolicy.Decide(ctx, _layer);
        // Caché tout en bas : derrière la barre des tâches, seule la tête dépasse.
        if (_hidePhase == HidePhase.Hidden && _hideSpot.Edge == HideEdge.Bottom)
            ZOrder.TopOfNormal(_pet.Handle, _speech.Windows);
        else
            ZOrder.Apply(_pet.Handle, _speech.Windows, _layer, _body.StandingOn, _world.Windows);
    }

    /// <summary>Une fenêtre au-dessus de lui le recouvre (au moins en partie).</summary>
    private bool IsCovered()
    {
        double size = Size;
        var me = new RectI((int)(_body.X - 40 * size), (int)(_body.Y - 100 * size), (int)(_body.X + 40 * size), (int)_body.Y);
        foreach (var w in WindowsAbovePet())
        {
            var b = w.Bounds;
            if (b.Left < me.Right && b.Right > me.Left && b.Top < me.Bottom && b.Bottom > me.Top) return true;
        }
        return false;
    }

    /// <summary>Le curseur est sur une fenêtre qui passe devant Colvert : il ne le sent pas.</summary>
    private bool CursorBlockedByWindow(double cx, double cy)
    {
        if (_layer == ZLayer.Front) return false;
        foreach (var w in WindowsAbovePet())
            if (w.Bounds.Contains(cx, cy)) return true;
        return false;
    }

    private IEnumerable<WindowInfo> WindowsAbovePet()
    {
        if (_layer == ZLayer.Front) yield break;
        foreach (var w in _world.Windows)
        {
            if (_layer == ZLayer.AboveWindow && w.Id == _body.StandingOn) yield break;
            yield return w;
        }
    }

    // ---------------------------------------------------------------- mode test

    public void TestOuch()
    {
        if (_hidden || MonitorOfPet is not { } m) return;
        EndHide(quiet: true);
        EndClimb(fall: false);
        Unglue(drop: false);
        _asleep = false;
        _awakeUntilUtc = DateTime.UtcNow.AddMinutes(30);
        _body.Drop();
        _body.Vx = 0;
        _body.Vy = 0;
        _body.Y = m.WorkArea.Top + 130 * m.Scale;
        _brain.ClearTrigger();
    }

    public void TestClimb()
    {
        if (_hidden) return;
        _asleep = false;
        _awakeUntilUtc = DateTime.UtcNow.AddMinutes(30);
        _needs.Energy = Math.Max(_needs.Energy, 60);
        if (!TryStartClimb()) _speech.SayLines(new[] { "Pas de fenêtre à escalader près de moi… Ouvre-en une qui touche le bas de l'écran !" });
    }
}
