using AVFoundation;
using Foundation;

namespace Panda.Mobile.Services;

public sealed partial class SoundVoice
{
    private readonly AVAudioPlayer _player;

    static SoundVoice()
    {
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.Ambient);
        session.SetActive(true);
    }

    public SoundVoice(byte[] wave)
    {
        ArgumentNullException.ThrowIfNull(wave);

        Duration = DurationOf(wave);
        using var data = NSData.FromArray(wave);
        _player = AVAudioPlayer.FromData(data, out var error) ?? throw new InvalidOperationException(error?.LocalizedDescription);
    }

    public TimeSpan Duration { get; }

    private void Start() => _player.Play();

    private void Release()
    {
        _player.Stop();
        _player.Dispose();
    }
}
