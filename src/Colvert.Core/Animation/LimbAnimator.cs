using Colvert.Core.Behavior;

namespace Colvert.Core.Animation;

/// <summary>Déplacement d'une patte (DIP, degrés) autour de son attache.</summary>
public readonly record struct FootTransform(double Dx, double Dy, double RotationDeg)
{
    public static readonly FootTransform Identity = new(0, 0, 0);
}

/// <param name="Blink">Les yeux sont fermés pour cette image (clignement).</param>
public readonly record struct LimbPose(FootTransform Foot1, FootTransform Foot2, bool Blink);

/// <summary>
/// Pattes et yeux, animés par le code à partir des pièces découpées dans les dessins de Flo :
/// pas de marche, pattes qui pendouillent quand on le tient, qui pédalent quand il tombe, clignements.
/// </summary>
public static class LimbAnimator
{
    public const double BlinkPeriod = 4.1, BlinkSeconds = 0.13;

    public static LimbPose Compute(PetState s, Pose p, double t, double stateTime)
    {
        FootTransform f1 = FootTransform.Identity, f2 = FootTransform.Identity;
        switch (s)
        {
            case PetState.Walking:
            case PetState.GoingToTarget:
            case PetState.ChasingBall:
            {
                // Deux pas par seconde et par patte, calés sur le rebond du corps (4 rebonds/s).
                double phase = 2 * Math.PI * 2 * t;
                f1 = Step(phase);
                f2 = Step(phase + Math.PI);
                break;
            }
            case PetState.Held:
                f1 = new FootTransform(0, 2, 12 * Math.Sin(2 * Math.PI * 1.3 * t));
                f2 = new FootTransform(0, 2, 12 * Math.Sin(2 * Math.PI * 1.3 * t + 0.9));
                break;
            case PetState.Falling:
            case PetState.Jumping when stateTime > 0.12:
                f1 = new FootTransform(0, 1, 18 * Math.Sin(2 * Math.PI * 4 * t));
                f2 = new FootTransform(0, 1, -18 * Math.Sin(2 * Math.PI * 4 * t));
                break;
            case PetState.Dancing:
                f1 = new FootTransform(0, -4 * Math.Max(0, Math.Sin(2 * Math.PI * 1.2 * t)), 0);
                f2 = new FootTransform(0, -4 * Math.Max(0, Math.Sin(2 * Math.PI * 1.2 * t + Math.PI)), 0);
                break;
            case PetState.Petted:
                f2 = new FootTransform(0, -2 * Math.Max(0, Math.Sin(2 * Math.PI * 3 * t)), 0);
                break;
            case PetState.Sulking:
            case PetState.Cornered:
            {
                // Il tape du pied de temps en temps.
                double u = Frac(t / 5.0);
                if (u < 0.2) f1 = new FootTransform(0, -2.5 * Math.Abs(Math.Sin(Math.PI * u / 0.1)), -6);
                break;
            }
            case PetState.Idle:
            {
                double u = Frac(t / 7.0);
                if (u < 0.08) f1 = new FootTransform(0, -2 * Math.Sin(Math.PI * u / 0.08), 0);
                break;
            }
        }
        return new LimbPose(f1, f2, IsBlinking(s, p, t));
    }

    private static FootTransform Step(double phase)
    {
        double sin = Math.Sin(phase);
        return new FootTransform(3 * sin, -3 * Math.Max(0, sin), 9 * sin);
    }

    /// <summary>Un clignement toutes les ~4 s (un double clignement une fois sur trois), seulement les yeux ouverts.</summary>
    public static bool IsBlinking(PetState s, Pose p, double t)
    {
        if (s is PetState.Sleeping or PetState.Surprised or PetState.Grumpy) return false;
        if (p is Pose.Joy or Pose.Laugh or Pose.Love or Pose.Sleep or Pose.Back or Pose.Angry) return false;
        double cycle = t / BlinkPeriod;
        double u = Frac(cycle) * BlinkPeriod;
        if (u < BlinkSeconds) return true;
        bool doubleBlink = ((long)Math.Floor(cycle)) % 3 == 0;
        return doubleBlink && u > 0.25 && u < 0.25 + BlinkSeconds;
    }

    private static double Frac(double x) => x - Math.Floor(x);
}
