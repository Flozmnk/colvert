using Colvert.Core.Behavior;

namespace Colvert.Core.Animation;

/// <summary>Mouvement de la tête par rapport au corps (en DIP et en degrés, pivot au cou).</summary>
public readonly record struct HeadTransform(double OffsetY, double RotationDeg)
{
    public static readonly HeadTransform Identity = new(0, 0);
}

/// <summary>
/// La tête bouge un peu en retard sur le corps (mouvement secondaire), hoche en parlant,
/// se penche vers le curseur ou quand il réfléchit : c'est ce qui rend Colvert souple.
/// </summary>
public static class HeadAnimator
{
    public const double MaxTilt = 10;

    /// <param name="talk">0 à 1 : ouverture de la « bouche » (syllabe en cours).</param>
    /// <param name="look">-1 à 1 : côté du curseur (négatif = à gauche), 0 si loin.</param>
    public static HeadTransform Compute(PetState s, Pose p, double t, double stateTime, double talk, double look)
    {
        double offset = 0, rot = 0;
        switch (s)
        {
            case PetState.Walking:
            case PetState.GoingToTarget:
            case PetState.ChasingBall:
                offset = -1.5 * Math.Abs(Math.Sin(Math.PI * 4 * t - 0.5));
                rot = -2 * Math.Sin(Math.PI * 4 * t - 0.6);
                break;
            case PetState.Sleeping:
                offset = 2;
                rot = 6 + Math.Sin(2 * Math.PI * 0.2 * t);
                break;
            case PetState.Sulking:
            case PetState.Cornered:
                offset = 2.5;
                rot = -3 + 0.8 * Math.Sin(2 * Math.PI * 0.15 * t);
                break;
            case PetState.Petted:
                rot = 5 * Math.Sin(2 * Math.PI * 0.8 * t);
                break;
            case PetState.Eating:
                offset = 3 * Math.Abs(Math.Sin(2 * Math.PI * 3 * t));
                break;
            case PetState.Dancing:
                rot = 8 * Math.Sin(2 * Math.PI * 1.2 * t);
                offset = -2 * Math.Abs(Math.Sin(2 * Math.PI * 2.4 * t));
                break;
            case PetState.Surprised:
                offset = stateTime < 0.25 ? -5 * (1 - stateTime / 0.25) : 0;
                break;
            case PetState.Grumpy:
                rot = stateTime < 0.5 ? 5 * (1 - stateTime / 0.5) * Math.Sin(2 * Math.PI * 9 * t) : 0;
                break;
            case PetState.Held:
            case PetState.Falling:
            case PetState.Jumping:
                rot = 4 * Math.Sin(2 * Math.PI * 2 * t);
                break;
            default:
                rot = 1.5 * Math.Sin(2 * Math.PI * 0.25 * t);
                offset = 0.6 * Math.Sin(2 * Math.PI * 0.3 * t + 0.6);
                if (p == Pose.Think) rot += 7;
                if (s == PetState.Idle) rot += 5 * Math.Clamp(look, -1, 1);
                break;
        }

        double k = Math.Clamp(talk, 0, 1);
        offset -= 2.5 * k;
        rot += 1.5 * k;
        return new HeadTransform(offset, Math.Clamp(rot, -MaxTilt, MaxTilt));
    }
}
