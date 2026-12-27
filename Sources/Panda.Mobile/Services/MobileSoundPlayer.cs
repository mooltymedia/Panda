using System.Collections.Concurrent;
using System.Diagnostics;
using Panda.Core.Configuration;
using Panda.Core.Sounds;

namespace Panda.Mobile.Services;

public sealed class MobileSoundPlayer(PandaSettings settings) : ISoundPlayer
{
    private readonly ConcurrentDictionary<SoundEffect, Lazy<byte[]>> _clips = new();

    public void Play(SoundEffect effect)
    {
        if (!settings.Sounds)
        {
            return;
        }

        _ = Task.Run(() => PlayAsync(effect));
    }

    private async Task PlayAsync(SoundEffect effect)
    {
        try
        {
            var wave = _clips.GetOrAdd(effect, key => new Lazy<byte[]>(() => SoundSynthesizer.CreateWave(key))).Value;
            using var voice = new SoundVoice(wave);
            await voice.PlayAsync();
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
    }
}
