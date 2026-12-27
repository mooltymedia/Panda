using Windows.Media.Core;
using Windows.Media.Playback;

namespace Panda.Mobile.Services;

public sealed partial class SoundVoice
{
    private readonly MediaPlayer _player;
    private readonly MediaSource _source;

    public SoundVoice(byte[] wave)
    {
        ArgumentNullException.ThrowIfNull(wave);

        Duration = DurationOf(wave);
        _source = MediaSource.CreateFromStream(new MemoryStream(wave).AsRandomAccessStream(), "audio/wav");
        _player = new MediaPlayer { Source = _source, AudioCategory = MediaPlayerAudioCategory.GameEffects };
        _player.CommandManager.IsEnabled = false;
    }

    public TimeSpan Duration { get; }

    private void Start() => _player.Play();

    private void Release()
    {
        _player.Dispose();
        _source.Dispose();
    }
}
