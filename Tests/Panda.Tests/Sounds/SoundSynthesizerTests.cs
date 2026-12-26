using System.Text;
using Panda.Core.Sounds;

namespace Panda.Tests.Sounds;

public sealed class SoundSynthesizerTests
{
    public static TheoryData<SoundEffect> Effects => [.. Enum.GetValues<SoundEffect>()];

    [Theory]
    [MemberData(nameof(Effects))]
    public void CreateWave_WritesAMono16BitWaveFile(SoundEffect effect)
    {
        var wave = SoundSynthesizer.CreateWave(effect);
        var samples = SoundSynthesizer.CreateSamples(effect);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(wave, 0, 4));
        Assert.Equal(wave.Length - 8, BitConverter.ToInt32(wave, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wave, 8, 4));
        Assert.Equal(1, BitConverter.ToInt16(wave, 20));
        Assert.Equal(1, BitConverter.ToInt16(wave, 22));
        Assert.Equal(SoundSynthesizer.SampleRate, BitConverter.ToInt32(wave, 24));
        Assert.Equal(16, BitConverter.ToInt16(wave, 34));
        Assert.Equal(samples.Length * 2, BitConverter.ToInt32(wave, 40));
        Assert.Equal(44 + (samples.Length * 2), wave.Length);
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void CreateSamples_IsAudibleShortAndNeverSaturated(SoundEffect effect)
    {
        var samples = SoundSynthesizer.CreateSamples(effect);
        var loudest = samples.Max(Math.Abs);

        Assert.InRange(loudest, 0.3, 0.5);
        Assert.InRange((double)samples.Length / SoundSynthesizer.SampleRate, 0.5, 2);
        Assert.InRange(Math.Abs(samples[^1]), 0, 0.01);
    }

    [Fact]
    public void CreateSamples_IsTheSameEachTime() =>
        Assert.Equal(SoundSynthesizer.CreateSamples(SoundEffect.Lead), SoundSynthesizer.CreateSamples(SoundEffect.Lead));
}
