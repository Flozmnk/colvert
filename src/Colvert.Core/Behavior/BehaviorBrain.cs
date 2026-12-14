using Colvert.Core.Emotion;

namespace Colvert.Core.Behavior;

public enum PetState
{
    Idle, Walking, Sitting, Sleeping, Falling, Held, Surprised, Petted, Sulking, GoingToTarget, Eating, ChasingBall,
    // Étape 2
    Cornered, Glued, Waving, Jumping,
    // Étape 3
    Grumpy, Dancing,
    // Jeux
    Tickled, Ouch, Climbing, Hiding,
}

/// <param name="TargetX">X d'un aliment ou de la balle à rejoindre, sinon null.</param>
/// <param name="PlatformX1">Bornes de la plateforme sous Colvert (pour faire demi-tour).</param>
/// <param name="OnWindowTop">Il est posé sur le haut d'une fenêtre (pas sur le sol).</param>
/// <param name="CanSitOnWindows">Amitié niveau 2 : il a le droit de s'asseoir sur les fenêtres.</param>
/// <param name="TargetIsPester">La cible est la fenêtre de Flo (pot-de-colle) : il y va d'un bon pas.</param>
public readonly record struct BrainInput(
    Mood Mood, bool Grounded, bool Held, double? TargetX, bool TargetIsBall,
    double PetX, double PlatformX1, double PlatformX2, bool CursorNear, double CursorX, double Scale,
    bool OnWindowTop = false, bool CanSitOnWindows = true, bool TargetIsPester = false);

/// <param name="Facing">-1 = regarde à gauche, +1 = à droite.</param>
public readonly record struct BrainOutput(PetState State, double DesiredVx, int Facing);

/// <summary>Choisit ce que fait Colvert, image après image. Il est paresseux : il marche lentement et s'assoit souvent.</summary>
public sealed class BehaviorBrain
{
    public const double WalkSpeed = 60;          // px/s à 100 %
    public const double TargetSpeedFactor = 2;   // il se dépêche pour la nourriture
    public const double PesterSpeedFactor = 1.5;
    public const double EdgeMargin = 20;
    public const double ReachDistance = 20;

    private readonly Random _rng;
    private double _duration;
    private int _facing = 1;
    private PetState? _forced;
    private double _forcedLeft;

    public BehaviorBrain(Random rng)
    {
        _rng = rng;
        Enter(PetState.Idle, Between(3, 8));
    }

    public PetState State { get; private set; } = PetState.Idle;
    public double StateTime { get; private set; }
    public int Facing => _facing;

    /// <summary>Impose une réaction pendant une durée (surprise, caresse, bouderie, repas).</summary>
    public void Trigger(PetState state, double seconds)
    {
        _forced = state;
        _forcedLeft = seconds;
        if (State != state) Enter(state, seconds);
    }

    /// <summary>Le fait regarder d'un côté (-1 gauche, +1 droite).</summary>
    public void Face(int dir)
    {
        if (dir != 0) _facing = Math.Sign(dir);
    }

    public void ClearTrigger()
    {
        _forced = null;
        _forcedLeft = 0;
    }

    public PetState? Forced => _forced;

    public BrainOutput Update(BrainInput i, double dt)
    {
        StateTime += dt;

        if (_forced is not null)
        {
            _forcedLeft -= dt;
            if (_forcedLeft <= 0)
            {
                _forced = null;
                Enter(PetState.Idle, Between(3, 8));
            }
        }

        if (i.Held) return Set(PetState.Held, 0);

        if (!i.Grounded)
        {
            if (_forced is PetState.Surprised or PetState.Jumping or PetState.Glued or PetState.Climbing or PetState.Hiding) return Set(_forced.Value, 0);
            return Set(PetState.Falling, 0);
        }

        if (_forced is { } forced) return Set(forced, 0);

        if (i.Mood == Mood.Asleep) return Set(PetState.Sleeping, 0);
        if (State is PetState.Sleeping or PetState.Falling or PetState.Held or PetState.Surprised)
            Enter(PetState.Idle, Between(3, 8));

        double scale = i.Scale > 0 ? i.Scale : 1;

        if (i.TargetX is { } tx)
        {
            var state = i.TargetIsBall ? PetState.ChasingBall : PetState.GoingToTarget;
            double dx = tx - i.PetX;
            if (dx != 0) _facing = Math.Sign(dx);
            double factor = i.TargetIsPester ? PesterSpeedFactor : TargetSpeedFactor;
            double vx = Math.Abs(dx) <= ReachDistance * scale ? 0 : _facing * WalkSpeed * factor * scale;
            return Set(state, vx);
        }
        if (State is PetState.GoingToTarget or PetState.ChasingBall)
            Enter(PetState.Idle, Between(3, 8));

        if (StateTime >= _duration) PickNext(i);
        if (State == PetState.Sitting && i.OnWindowTop && !i.CanSitOnWindows)
            Enter(PetState.Walking, Between(4, 10));

        switch (State)
        {
            case PetState.Walking:
            {
                double margin = EdgeMargin * scale;
                double lo = i.PlatformX1 + margin, hi = i.PlatformX2 - margin;
                if (hi <= lo) return Set(PetState.Idle, 0);
                double speed = WalkSpeed * scale;
                double next = i.PetX + _facing * speed * dt;
                if (next > hi) _facing = -1;
                else if (next < lo) _facing = 1;
                return Set(PetState.Walking, _facing * speed);
            }
            case PetState.Idle when i.CursorNear:
                if (i.CursorX != i.PetX) _facing = Math.Sign(i.CursorX - i.PetX);
                return Set(PetState.Idle, 0);
            default:
                return Set(State, 0);
        }
    }

    private void PickNext(BrainInput i)
    {
        if (State != PetState.Idle)
        {
            Enter(PetState.Idle, Between(3, 8));
            return;
        }
        double r = _rng.NextDouble();
        if (r < 0.60)
        {
            _facing = _rng.NextDouble() < 0.5 ? -1 : 1;
            Enter(PetState.Walking, Between(4, 10));
        }
        else if (r < 0.85)
        {
            if (i.OnWindowTop && !i.CanSitOnWindows) Enter(PetState.Walking, Between(4, 10));
            else Enter(PetState.Sitting, Between(10, 30));
        }
        else Enter(PetState.Idle, Between(3, 8));
    }

    private BrainOutput Set(PetState s, double vx)
    {
        if (s != State) Enter(s, _duration);
        return new BrainOutput(s, vx, _facing);
    }

    private void Enter(PetState s, double duration)
    {
        State = s;
        StateTime = 0;
        _duration = duration;
    }

    private double Between(double a, double b) => a + _rng.NextDouble() * (b - a);
}
