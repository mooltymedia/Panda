using Panda.Core.Configuration;

namespace Panda.Services;

public sealed class MemorySettingsStore(PandaSettings settings) : IPandaSettingsStore
{
    public PandaSettings Settings { get; } = settings;

    public void Save()
    {
    }
}
