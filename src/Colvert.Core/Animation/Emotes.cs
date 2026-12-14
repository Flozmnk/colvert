using Colvert.Core.Behavior;

namespace Colvert.Core.Animation;

/// <summary>Petits symboles animés autour de la tête, dans l'esprit des émotions des habitants (dessins originaux).</summary>
public enum EmoteKind { None, Sparkles, Notes, Hearts, Anger, Gloom, Sweat, Exclaim, Question, Zzz, Flowers }

public enum Glyph { Star, Note, Heart, Vein, Puff, Drop, Swirl, Exclaim, Question, Z, Flower, Burst }

/// <summary>Une particule à dessiner. (X, Y) en DIP par rapport au sommet de la tête ; Y négatif = au-dessus.</summary>
public readonly record struct EmoteParticle(int Slot, Glyph Glyph, double X, double Y, double Scale, double Rotation, double Opacity);

public static class EmoteResolver
{
    public static EmoteKind Resolve(PetState s, Pose p) => s switch
    {
        PetState.Sleeping => EmoteKind.Zzz,
        PetState.Petted => EmoteKind.Hearts,
        PetState.Dancing => EmoteKind.Notes,
        PetState.Grumpy => EmoteKind.Anger,
        PetState.Surprised => EmoteKind.Exclaim,
        PetState.Held or PetState.Falling => EmoteKind.Sweat,
        PetState.Jumping or PetState.Eating => EmoteKind.Sparkles,
        PetState.Sulking or PetState.Cornered => EmoteKind.Gloom,
        PetState.Walking or PetState.GoingToTarget or PetState.ChasingBall or PetState.Waving => EmoteKind.None,
        _ => p switch
        {
            Pose.Joy => EmoteKind.Sparkles,
            Pose.Laugh => EmoteKind.Flowers,
            Pose.Love => EmoteKind.Hearts,
            Pose.Sad => EmoteKind.Gloom,
            Pose.Angry => EmoteKind.Anger,
            Pose.Think => EmoteKind.Question,
            Pose.Sleep => EmoteKind.Zzz,
            Pose.Surprised => EmoteKind.Exclaim,
            _ => EmoteKind.None,
        },
    };
}

public static class EmoteAnimator
{
    /// <param name="t">Secondes depuis l'apparition de l'emote.</param>
    public static IReadOnlyList<EmoteParticle> Particles(EmoteKind kind, double t)
    {
        var list = new List<EmoteParticle>(6);
        if (t < 0) t = 0;
        switch (kind)
        {
            case EmoteKind.Sparkles:
            {
                var spots = new[] { (-42.0, -8.0), (40.0, -22.0), (-30.0, -38.0), (34.0, 4.0) };
                for (int i = 0; i < spots.Length; i++)
                {
                    double tw = Math.Abs(Math.Sin(Math.PI * (t * 1.1 + i * 0.27)));
                    list.Add(new(i, Glyph.Star, spots[i].Item1, spots[i].Item2, 0.4 + 0.6 * tw, 25 * t + i * 20, Intro(t) * tw));
                }
                break;
            }
            case EmoteKind.Notes:
                Rising(list, Glyph.Note, t, period: 1.8, count: 3, spread: 26, rise: 48, wobble: 6, spin: 14);
                break;
            case EmoteKind.Hearts:
                Rising(list, Glyph.Heart, t, period: 2.0, count: 3, spread: 22, rise: 44, wobble: 5, spin: 8);
                break;
            case EmoteKind.Anger:
            {
                double pulse = 0.85 + 0.25 * Math.Abs(Math.Sin(2 * Math.PI * 2 * t));
                list.Add(new(0, Glyph.Vein, 28, 8, pulse * Pop(t), 0, 1));
                double u = Frac(t / 1.2);
                list.Add(new(1, Glyph.Puff, -32 - 14 * u, -4 - 10 * u, 0.6 + 0.6 * u, 0, Math.Sin(Math.PI * u) * Intro(t)));
                break;
            }
            case EmoteKind.Gloom:
            {
                list.Add(new(0, Glyph.Swirl, 0, -22 + 2 * Math.Sin(2 * Math.PI * 0.5 * t), 1, 90 * t, 0.85 * Intro(t)));
                double u = Frac(t / 1.6);
                list.Add(new(1, Glyph.Drop, 34, 6 + 14 * u, 0.9, 0, Math.Sin(Math.PI * u) * Intro(t)));
                break;
            }
            case EmoteKind.Sweat:
                for (int i = 0; i < 2; i++)
                {
                    double u = Frac(t / 0.7 + i * 0.5);
                    double side = i == 0 ? -1 : 1;
                    list.Add(new(i, Glyph.Drop, side * (30 + 16 * u), -6 - 12 * u + 20 * u * u, 0.8, side * 30, Math.Sin(Math.PI * u)));
                }
                break;
            case EmoteKind.Exclaim:
                list.Add(new(0, Glyph.Exclaim, 30, -24, Pop(t), 8, 1));
                list.Add(new(1, Glyph.Burst, -32, -20, Pop(t - 0.05), -10, 1));
                break;
            case EmoteKind.Question:
                list.Add(new(0, Glyph.Question, 30 + 2 * Math.Sin(2 * Math.PI * 0.4 * t), -22 + 3 * Math.Sin(2 * Math.PI * 0.8 * t),
                    Pop(t), 12 * Math.Sin(2 * Math.PI * 0.8 * t), 1));
                break;
            case EmoteKind.Zzz:
                for (int i = 0; i < 3; i++)
                {
                    double u = Frac(t / 2.4 + i / 3.0);
                    list.Add(new(i, Glyph.Z, 18 + 22 * u + 4 * Math.Sin(2 * Math.PI * u), -4 - 44 * u, 0.5 + 0.7 * u, -10 + 20 * u,
                        Math.Sin(Math.PI * u)));
                }
                break;
            case EmoteKind.Flowers:
            {
                var spots = new[] { (-40.0, -4.0), (38.0, -14.0), (-26.0, -34.0), (24.0, -36.0) };
                for (int i = 0; i < spots.Length; i++)
                {
                    double u = Frac(t / 1.6 + i * 0.25);
                    double pop = u < 0.2 ? Ease(u / 0.2) * 1.15 : 1.15 - 0.15 * Math.Min(1, (u - 0.2) / 0.2);
                    list.Add(new(i, Glyph.Flower, spots[i].Item1, spots[i].Item2, pop, 60 * t + i * 30, Math.Min(1, (1 - u) * 3)));
                }
                break;
            }
        }
        return list;
    }

    private static void Rising(List<EmoteParticle> list, Glyph glyph, double t, double period, int count,
        double spread, double rise, double wobble, double spin)
    {
        for (int i = 0; i < count; i++)
        {
            double u = Frac(t / period + (double)i / count);
            double side = i % 2 == 0 ? -1 : 1;
            double x = side * (spread + 14 * u) + wobble * Math.Sin(2 * Math.PI * 2 * u);
            double y = -6 - rise * u;
            list.Add(new(i, glyph, x, y, 0.75 + 0.3 * u, spin * Math.Sin(2 * Math.PI * 2 * u), Math.Sin(Math.PI * u) * Intro(t)));
        }
    }

    /// <summary>Apparition avec un petit dépassement (0 → 1,25 → 1 en 0,3 s).</summary>
    public static double Pop(double t)
    {
        if (t <= 0) return 0;
        if (t < 0.18) return 1.25 * Ease(t / 0.18);
        if (t < 0.3) return 1.25 - 0.25 * Ease((t - 0.18) / 0.12);
        return 1;
    }

    private static double Intro(double t) => Math.Clamp(t / 0.25, 0, 1);
    private static double Ease(double u) => 1 - (1 - u) * (1 - u);
    private static double Frac(double x) => x - Math.Floor(x);
}
