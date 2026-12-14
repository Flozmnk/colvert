using System.Text;
using Colvert.Core.Voice;

namespace Colvert.Tests;

public class BabbleTests
{
    private static readonly VoiceParams V = new();

    [Fact]
    public void One_syllable_per_char_with_monotonic_starts()
    {
        const string text = "Salut, moi c'est Colvert !";
        var plan = Babble.Plan(text, V);
        Assert.Equal(text.Length, plan.Count);
        for (int i = 1; i < plan.Count; i++)
        {
            Assert.Equal(i, plan[i].CharIndex);
            Assert.Equal(plan[i - 1].Start + plan[i - 1].Duration, plan[i].Start, 9);
        }
    }

    [Fact]
    public void Spaces_and_punctuation_are_silent_pauses()
    {
        var plan = Babble.Plan("a b,c.", V);
        Assert.False(plan[0].Silent);
        Assert.Equal(0.062, plan[0].Duration, 9);
        Assert.True(plan[1].Silent);
        Assert.Equal(0.04, plan[1].Duration, 9);
        Assert.True(plan[3].Silent);
        Assert.Equal(0.12, plan[3].Duration, 9);
        Assert.True(plan[5].Silent);
        Assert.Equal(0.22, plan[5].Duration, 9);
    }

    [Fact]
    public void Question_raises_pitch_of_last_3_syllables()
    {
        var q = Babble.Plan("Tu viens?", V);
        var d = Babble.Plan("Tu viens.", V);
        for (int i = 0; i < 5; i++) Assert.Equal(d[i].Pitch, q[i].Pitch, 9);
        for (int i = 5; i < 8; i++) Assert.Equal(d[i].Pitch * 1.12, q[i].Pitch, 9);
    }

    [Fact]
    public void Exclamation_is_louder_and_higher()
    {
        var e = Babble.Plan("Oui!", V);
        var d = Babble.Plan("Oui.", V);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(d[i].Pitch * 1.08, e[i].Pitch, 9);
            Assert.Equal(1.2, e[i].Gain, 9);
        }
    }

    [Fact]
    public void Wav_header_is_valid()
    {
        var plan = Babble.Plan("Coucou", V);
        var wav = Babble.ToWav(plan, V);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(1, BitConverter.ToInt16(wav, 20));
        Assert.Equal(1, BitConverter.ToInt16(wav, 22));
        Assert.Equal(22050, BitConverter.ToInt32(wav, 24));
        Assert.Equal(16, BitConverter.ToInt16(wav, 34));
        int dataBytes = BitConverter.ToInt32(wav, 40);
        Assert.Equal(wav.Length - 44, dataBytes);
        int expectedSamples = (int)Math.Ceiling(6 * 0.062 * 22050);
        Assert.Equal(expectedSamples * 2, dataBytes);
        Assert.Contains(wav.Skip(44), b => b != 0); // il y a du son
    }

    [Theory]
    [InlineData("héhéhé 🦆")]
    [InlineData("…")]
    [InlineData("")]
    [InlineData("!!!???")]
    public void Handles_accents_emoji_and_empty(string text)
    {
        var plan = Babble.Plan(text, V);
        var wav = Babble.ToWav(plan, V);
        Assert.True(wav.Length >= 44);
        Assert.True((wav.Length - 44) / 2.0 / 22050 <= 15.01);
    }

    [Fact]
    public void Very_long_text_is_capped_at_15_seconds()
    {
        var plan = Babble.Plan(new string('a', 1000), V);
        Assert.True(plan[^1].Start <= 15);
        var wav = Babble.ToWav(plan, V);
        Assert.True((wav.Length - 44) / 2.0 / 22050 <= 15.01);
    }

    [Fact]
    public void Accented_letters_are_voiced()
    {
        var plan = Babble.Plan("é", V);
        Assert.False(plan[0].Silent);
        Assert.Equal(VowelClass.E, plan[0].Vowel);
    }

    [Fact]
    public void Same_text_same_audio()
    {
        var a = Babble.ToWav(Babble.Plan("J'ai faim, héhéhé", V), V);
        var b = Babble.ToWav(Babble.Plan("J'ai faim, héhéhé", V), V);
        Assert.Equal(a, b);
    }
}
