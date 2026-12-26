using System.IO;
using System.Media;
using Panda.Core.Configuration;
using Panda.Core.Sounds;

namespace Panda.Services;

public sealed class WaveSoundPlayer(PandaSettings settings) : ISoundPlayer, IDisposable
{
    private readonly Dictionary<SoundEffect, SoundPlayer> _players = [];

    public void Play(SoundEffect effect)
    {
        if (!settings.Sounds || !string.IsNullOrWhiteSpace(settings.CaptureDirectory))
        {
            return;
        }

        if (!_players.TryGetValue(effect, out var player))
        {
            player = new SoundPlayer(new MemoryStream(SoundSynthesizer.CreateWave(effect)));
            player.Load();
            _players[effect] = player;
        }

        player.Play();
    }

    public void Dispose()
    {
        foreach (var player in _players.Values)
        {
            player.Stop();
            player.Stream?.Dispose();
            player.Dispose();
        }

        _players.Clear();
    }
}
