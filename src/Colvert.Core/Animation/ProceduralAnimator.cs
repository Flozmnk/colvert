using Colvert.Core.Behavior;

namespace Colvert.Core.Animation;

/// <summary>Déformation à appliquer au sprite (à 100 %, sans le miroir de direction).</summary>
public readonly record struct AnimTransform(double OffsetY, double ScaleX, double ScaleY, double RotationDeg)
{
    public static readonly AnimTransform Identity = new(0, 1, 1, 0);
}

/// <summary>Donne vie aux images fixes : rebond de marche, respiration, écrasement à l'atterrissage…</summary>
public static class ProceduralAnimator
{
    public const double WalkBob = 4, WalkBobHz = 4, WalkTilt = 4;
    public const double Breath = 0.02, BreathHz = 0.3;
    public const double Squash = 0.2, SquashTime = 0.15;
    public const double OuchSquash = 0.38;

    public static AnimTransform Compute(PetState s, double t, double stateTime, double sinceLanding)
    {
        double offsetY = 0, sx = 1, sy = 1, rot = 0;

        switch (s)
        {
            case PetState.Walking:
            case PetState.GoingToTarget:
            case PetState.ChasingBall:
                offsetY = -WalkBob * Math.Abs(Math.Sin(Math.PI * WalkBobHz * t));
                rot = WalkTilt * Math.Sin(Math.PI * WalkBobHz * t);
                break;
            case PetState.Held:
                rot = 8 * Math.Sin(2 * Math.PI * 1.5 * t);
                sy = 1.04;
                sx = 0.98;
                break;
            case PetState.Falling:
                sx = 0.96;
                sy = 1.05;
                break;
            case PetState.Jumping:
                if (stateTime < 0.12)
                {
                    // Il s'accroupit avant de sauter…
                    double c = Math.Sin(Math.PI / 2 * stateTime / 0.12);
                    sx = 1 + 0.12 * c;
                    sy = 1 - 0.14 * c;
                }
                else if (stateTime < 0.45)
                {
                    // … puis s'étire en décollant.
                    double u = (stateTime - 0.12) / 0.33;
                    sx = 1 - 0.08 * (1 - u);
                    sy = 1 + 0.10 * (1 - u);
                }
                break;
            case PetState.Glued:
                offsetY = 3 * Math.Sin(2 * Math.PI * 1.0 * t);
                break;
            case PetState.Cornered:
                Breathe(0.01, 0.2, t, ref sx, ref sy);
                break;
            case PetState.Dancing:
                offsetY = -5 * Math.Abs(Math.Sin(2 * Math.PI * 1.2 * t));
                rot = 6 * Math.Sin(2 * Math.PI * 0.6 * t);
                break;
            case PetState.Grumpy:
                double shake = stateTime < 0.5 ? 1 - stateTime / 0.5 : 0;
                rot = 4 * shake * Math.Sin(2 * Math.PI * 9 * t);
                Breathe(0.015, 0.8, t, ref sx, ref sy);
                break;
            case PetState.Waving:
                rot = 3 * Math.Sin(2 * Math.PI * 2.0 * t);
                break;
            case PetState.Sleeping:
                Breathe(0.03, 0.2, t, ref sx, ref sy);
                break;
            case PetState.Sitting:
                Breathe(0.01, BreathHz, t, ref sx, ref sy);
                break;
            case PetState.Eating:
                offsetY = -3 * Math.Abs(Math.Sin(2 * Math.PI * 3 * t));
                break;
            case PetState.Petted:
                rot = 3 * Math.Sin(2 * Math.PI * 1.0 * t);
                Breathe(Breath, BreathHz, t, ref sx, ref sy);
                break;
            case PetState.Ouch:
            {
                // Écrasé au sol, puis il se relève doucement en vacillant un peu.
                double flat = stateTime < 0.25 ? 1 : Math.Max(0, 1 - (stateTime - 0.25) / 0.9);
                flat = flat * flat * (3 - 2 * flat);
                sx = 1 + OuchSquash * 0.8 * flat;
                sy = 1 - OuchSquash * flat;
                double wobble = Math.Max(0, 1 - stateTime / 2.2);
                rot = 4 * wobble * Math.Sin(2 * Math.PI * 1.3 * t);
                break;
            }
            case PetState.Climbing:
                offsetY = -3 * Math.Abs(Math.Sin(2 * Math.PI * 1.5 * t));
                rot = 5 * Math.Sin(2 * Math.PI * 1.5 * t);
                break;
            case PetState.Tickled:
                offsetY = -4 * Math.Abs(Math.Sin(2 * Math.PI * 3 * t));
                rot = 6 * Math.Sin(2 * Math.PI * 2.5 * t);
                break;
            case PetState.Surprised:
                double pop = stateTime < 0.2 ? 1 - stateTime / 0.2 : 0;
                sx = 1 - 0.08 * pop;
                sy = 1 + 0.12 * pop;
                break;
            default:
                Breathe(Breath, BreathHz, t, ref sx, ref sy);
                break;
        }

        if (sinceLanding >= 0 && sinceLanding < SquashTime && s is not (PetState.Held or PetState.Ouch))
        {
            double k = 1 - sinceLanding / SquashTime;
            sx *= 1 + Squash * k;
            sy *= 1 - Squash * k;
        }
        return new AnimTransform(offsetY, sx, sy, rot);
    }

    private static void Breathe(double amplitude, double hz, double t, ref double sx, ref double sy)
    {
        double w = Math.Sin(2 * Math.PI * hz * t);
        sy = 1 + amplitude * w;
        sx = 1 - amplitude * 0.5 * w;
    }
}
