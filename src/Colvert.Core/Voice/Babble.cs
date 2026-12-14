namespace Colvert.Core.Voice;

/// <summary>Voix de Colvert. Paresseux : plus grave et plus lent que la moyenne.</summary>
public sealed record VoiceParams(double BasePitch = 200, double SyllableSeconds = 0.062, double Volume = 0.7, int SampleRate = 22050);

public enum VowelClass { A, E, I, O, U }

/// <summary>Un son par caractère du texte. Les espaces et la ponctuation sont des silences.</summary>
public readonly record struct Syllable(int CharIndex, double Start, double Duration, double Pitch, VowelClass Vowel, double Gain, bool Silent);

/// <summary>
/// Le « babillage » : chaque lettre devient une petite syllabe chantée, synthétisée ici même
/// (aucun échantillon sonore externe).
/// </summary>
public static class Babble
{
    public const double MaxSeconds = 15;
    public const double SpacePause = 0.04, CommaPause = 0.12, SentencePause = 0.22, SymbolPause = 0.03;
    public const double QuestionLift = 1.12, ExclamationPitch = 1.08, ExclamationGain = 1.2;

    private static readonly Dictionary<VowelClass, (double f1, double f2)> Formants = new()
    {
        [VowelClass.A] = (800, 1200),
        [VowelClass.E] = (500, 1900),
        [VowelClass.I] = (300, 2300),
        [VowelClass.O] = (500, 900),
        [VowelClass.U] = (320, 800),
    };

    public static IReadOnlyList<Syllable> Plan(string? text, VoiceParams v)
    {
        text ??= string.Empty;
        var list = new List<Syllable>(text.Length);
        double t = 0;
        int sentenceStart = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            char letter = BaseLetter(c);
            Syllable s;
            if (letter != '\0')
            {
                double jitter = (Hash(letter, i) % 61 - 30) / 1000.0;
                double pitch = v.BasePitch * Math.Pow(2, ((letter - 'a') % 7 - 3) / 24.0) * (1 + jitter);
                s = new Syllable(i, t, v.SyllableSeconds, pitch, VowelFor(letter), 1.0, false);
            }
            else
            {
                double pause = c switch
                {
                    ' ' or '\n' or '\t' => SpacePause,
                    ',' or ';' or ':' => CommaPause,
                    '.' or '!' or '?' or '…' => SentencePause,
                    _ => SymbolPause,
                };
                s = new Syllable(i, t, pause, 0, VowelClass.A, 0, true);
            }

            if (t >= MaxSeconds) s = s with { Start = MaxSeconds, Duration = 0, Silent = true, Gain = 0 };
            else if (t + s.Duration > MaxSeconds) s = s with { Duration = MaxSeconds - t };
            list.Add(s);
            t = Math.Min(MaxSeconds, t + s.Duration);

            if (c is '!' or '?' or '.' or '…')
            {
                if (c == '!') ApplyExclamation(list, sentenceStart, list.Count - 1);
                if (c == '?') ApplyQuestion(list, list.Count - 1);
                sentenceStart = list.Count;
            }
        }
        return list;
    }

    private static void ApplyExclamation(List<Syllable> list, int from, int to)
    {
        for (int k = from; k < to; k++)
            if (!list[k].Silent)
                list[k] = list[k] with { Pitch = list[k].Pitch * ExclamationPitch, Gain = list[k].Gain * ExclamationGain };
    }

    private static void ApplyQuestion(List<Syllable> list, int questionIndex)
    {
        int lifted = 0;
        for (int k = questionIndex - 1; k >= 0 && lifted < 3; k--)
        {
            if (list[k].Silent) continue;
            list[k] = list[k] with { Pitch = list[k].Pitch * QuestionLift };
            lifted++;
        }
    }

    /// <summary>Lettre de base en minuscule (accents retirés), ou '\0' si ce n'est pas une lettre ni un chiffre.</summary>
    private static char BaseLetter(char c)
    {
        char l = char.ToLowerInvariant(c);
        if (l >= 'a' && l <= 'z') return l;
        if (l >= '0' && l <= '9') return (char)('a' + (l - '0'));
        return l switch
        {
            'à' or 'â' or 'ä' or 'á' or 'æ' => 'a',
            'é' or 'è' or 'ê' or 'ë' => 'e',
            'î' or 'ï' or 'í' => 'i',
            'ô' or 'ö' or 'ó' or 'œ' => 'o',
            'ù' or 'û' or 'ü' or 'ú' => 'u',
            'ç' => 'c',
            'ÿ' => 'y',
            _ => '\0',
        };
    }

    private static VowelClass VowelFor(char letter) => letter switch
    {
        'a' => VowelClass.A,
        'e' => VowelClass.E,
        'i' or 'y' => VowelClass.I,
        'o' => VowelClass.O,
        'u' => VowelClass.U,
        _ => (VowelClass)((letter - 'a') % 5),
    };

    private static int Hash(char c, int index)
    {
        unchecked
        {
            uint h = 2166136261;
            h = (h ^ c) * 16777619;
            h = (h ^ (uint)index) * 16777619;
            h = (h ^ (uint)(index >> 8)) * 16777619;
            return (int)(h % 1000);
        }
    }

    /// <summary>Fabrique le son (WAV PCM 16 bits mono) d'un plan de syllabes.</summary>
    public static byte[] ToWav(IReadOnlyList<Syllable> plan, VoiceParams v)
    {
        double total = 0;
        foreach (var s in plan) total = Math.Max(total, s.Start + s.Duration);
        total = Math.Min(total, MaxSeconds);
        int n = (int)Math.Ceiling(total * v.SampleRate);
        var buffer = new double[n];

        foreach (var s in plan)
        {
            if (s.Silent || s.Duration <= 0 || s.Gain <= 0) continue;
            Render(buffer, s, v.SampleRate);
        }

        double peak = 0;
        foreach (var x in buffer) peak = Math.Max(peak, Math.Abs(x));
        double norm = peak > 0 ? v.Volume * 0.9 * short.MaxValue / peak : 0;

        int dataBytes = n * 2;
        var wav = new byte[44 + dataBytes];
        using (var ms = new MemoryStream(wav))
        using (var w = new BinaryWriter(ms))
        {
            w.Write("RIFF"u8);
            w.Write(36 + dataBytes);
            w.Write("WAVE"u8);
            w.Write("fmt "u8);
            w.Write(16);
            w.Write((short)1);              // PCM
            w.Write((short)1);              // mono
            w.Write(v.SampleRate);
            w.Write(v.SampleRate * 2);      // octets par seconde
            w.Write((short)2);              // alignement
            w.Write((short)16);             // bits
            w.Write("data"u8);
            w.Write(dataBytes);
            foreach (var x in buffer)
                w.Write((short)Math.Clamp(Math.Round(x * norm), short.MinValue, short.MaxValue));
        }
        return wav;
    }

    private static void Render(double[] buffer, Syllable s, int sampleRate)
    {
        var (f1, f2) = Formants[s.Vowel];
        int start = (int)(s.Start * sampleRate);
        int count = Math.Min((int)(s.Duration * sampleRate), buffer.Length - start);
        if (count <= 0 || start < 0) return;

        int harmonics = Math.Max(1, Math.Min(20, (int)(4000 / s.Pitch)));
        var amps = new double[harmonics + 1];
        for (int k = 1; k <= harmonics; k++)
        {
            double f = k * s.Pitch;
            amps[k] = Math.Pow(k, -0.7) * (Gauss(f, f1, 130) + 0.7 * Gauss(f, f2, 200) + 0.04);
        }

        double attack = 0.006 * sampleRate;
        double releaseStart = count * 0.6;
        double phase = 0;
        for (int j = 0; j < count; j++)
        {
            double u = (double)j / count;
            double pitch = s.Pitch * (1 - 0.05 * u);
            phase += 2 * Math.PI * pitch / sampleRate;

            double env = j < attack ? j / attack : 1;
            if (j > releaseStart) env *= 1 - (j - releaseStart) / (count - releaseStart);

            double sample = 0;
            for (int k = 1; k <= harmonics; k++) sample += amps[k] * Math.Sin(k * phase);
            buffer[start + j] += sample * env * s.Gain;
        }
    }

    private static double Gauss(double f, double center, double width) =>
        Math.Exp(-((f - center) * (f - center)) / (2 * width * width));
}
