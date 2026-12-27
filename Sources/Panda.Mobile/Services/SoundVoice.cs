using Panda.Core.Sounds;

namespace Panda.Mobile.Services;

public sealed partial class SoundVoice : IDisposable
{
    public const int HeaderSize = 44;

    private static readonly TimeSpan Tail = TimeSpan.FromMilliseconds(300);

    public async Task PlayAsync()
    {
        Start();
        await Task.Delay(Duration + Tail);
    }

    public void Dispose() => Release();

    private static TimeSpan DurationOf(byte[] wave) =>
        TimeSpan.FromSeconds((wave.Length - HeaderSize) / (double)(SoundSynthesizer.SampleRate * sizeof(short)));
}
