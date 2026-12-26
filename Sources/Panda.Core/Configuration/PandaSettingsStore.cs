namespace Panda.Core.Configuration;

public interface IPandaSettingsStore
{
    PandaSettings Settings { get; }

    void Save();
}

public sealed class PandaSettingsStore(PandaSettings settings, string filePath) : IPandaSettingsStore
{
    public PandaSettings Settings { get; } = settings;

    public void Save() => PandaSettingsFile.SaveUserSettings(filePath, Settings);
}
