namespace Panda.Core.Sounds;

public static class SoundSynthesizer
{
    public const int SampleRate = 44100;

    private const double Peak = 0.42;
    private const double Tail = 0.9;

    private const double C5 = 523.25;
    private const double E5 = 659.25;
    private const double G5 = 783.99;
    private const double C6 = 1046.50;
    private const double E6 = 1318.51;
    private const double G6 = 1567.98;
    private const double C7 = 2093.00;

    public static byte[] CreateWave(SoundEffect effect) => ToWave(CreateSamples(effect));

    public static double[] CreateSamples(SoundEffect effect)
    {
        Note[] notes = effect switch
        {
            SoundEffect.Tick => [new(C6, 0, 0.8), new(E6, 0.07, 1)],
            SoundEffect.BigTick => [new(C6, 0, 0.8), new(E6, 0.07, 0.9), new(G6, 0.14, 1)],
            SoundEffect.Undo => [new(E5, 0, 0.8), new(C5, 0.09, 0.9)],
            SoundEffect.Lead => [new(G5, 0, 0.7), new(C6, 0.09, 0.8), new(E6, 0.18, 0.9), new(G6, 0.27, 1), new(C7, 0.42, 0.7)],
            SoundEffect.Celebration =>
            [
                new(C5, 0, 0.7), new(E5, 0.1, 0.7), new(G5, 0.2, 0.8), new(C6, 0.3, 0.9),
                new(E6, 0.4, 0.9), new(G6, 0.5, 1), new(C6, 0.72, 0.6), new(E6, 0.72, 0.6), new(G6, 0.72, 0.6), new(C7, 0.72, 0.8),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null),
        };

        var samples = new double[(int)((notes.Max(note => note.Start) + Tail) * SampleRate)];
        foreach (var note in notes)
        {
            Add(samples, note);
        }

        Normalize(samples);
        return samples;
    }

    private static void Add(double[] samples, Note note)
    {
        var first = (int)(note.Start * SampleRate);
        for (var index = first; index < samples.Length; index++)
        {
            var time = (double)(index - first) / SampleRate;
            var attack = Math.Min(1, time / 0.004);
            var body = Math.Sin(2 * Math.PI * note.Frequency * time) * Math.Exp(-time * 7);
            var shine = Math.Sin(2 * Math.PI * note.Frequency * 4 * time) * Math.Exp(-time * 22) * 0.3;
            var warmth = Math.Sin(2 * Math.PI * note.Frequency / 2 * time) * Math.Exp(-time * 9) * 0.2;
            samples[index] += (body + shine + warmth) * attack * note.Volume;
        }
    }

    private static void Normalize(double[] samples)
    {
        var loudest = samples.Max(Math.Abs);
        if (loudest <= 0)
        {
            return;
        }

        var fadeStart = samples.Length - (SampleRate / 20);
        for (var index = 0; index < samples.Length; index++)
        {
            var fade = index < fadeStart ? 1 : (double)(samples.Length - index) / (samples.Length - fadeStart);
            samples[index] = samples[index] / loudest * Peak * fade;
        }
    }

    private static byte[] ToWave(double[] samples)
    {
        const int bytesPerSample = 2;
        var dataLength = samples.Length * bytesPerSample;

        using var stream = new MemoryStream(44 + dataLength);
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * bytesPerSample);
        writer.Write((short)bytesPerSample);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataLength);

        foreach (var sample in samples)
        {
            writer.Write((short)Math.Round(Math.Clamp(sample, -1, 1) * short.MaxValue));
        }

        writer.Flush();
        return stream.ToArray();
    }

    private readonly record struct Note(double Frequency, double Start, double Volume);
}
