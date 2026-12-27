using Android.Media;
using Panda.Core.Sounds;

namespace Panda.Mobile.Services;

public sealed partial class SoundVoice
{
    private readonly AudioTrack _track;

    public SoundVoice(byte[] wave)
    {
        ArgumentNullException.ThrowIfNull(wave);

        Duration = DurationOf(wave);
        var size = wave.Length - HeaderSize;
        using var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Sonification)!.Build()!;
        using var format = new AudioFormat.Builder()
            .SetEncoding(Encoding.Pcm16bit)!
            .SetSampleRate(SoundSynthesizer.SampleRate)!
            .SetChannelMask(ChannelOut.Mono)!
            .Build()!;
        _track = new AudioTrack.Builder()
            .SetAudioAttributes(attributes)
            .SetAudioFormat(format)
            .SetBufferSizeInBytes(size)
            .SetTransferMode(AudioTrackMode.Static)
            .Build();
        _track.Write(wave, HeaderSize, size);
    }

    public TimeSpan Duration { get; }

    private void Start() => _track.Play();

    private void Release()
    {
        _track.Release();
        _track.Dispose();
    }
}
