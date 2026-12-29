using System.Text.Json.Nodes;
using Panda.Core.Configuration;
using Panda.Tests.Data;

namespace Panda.Tests.Configuration;

public sealed class PandaSettingsTests
{
    [Fact]
    public void EnsureExists_WritesTheDefaultSettingsOnlyOnce()
    {
        using var database = new TemporaryDatabase();
        var filePath = Path.Combine(database.Directory, PandaSettingsFile.FileName);

        Assert.True(PandaSettingsFile.EnsureExists(filePath));
        Assert.False(PandaSettingsFile.EnsureExists(filePath));

        var section = ReadSection(filePath);
        Assert.Equal(AppThemes.Light, (string?)section[nameof(PandaSettings.Theme)]);
        Assert.True((bool?)section[nameof(PandaSettings.Sounds)]);
        Assert.True((bool?)section[nameof(PandaSettings.Animations)]);
        Assert.Equal(string.Empty, (string?)section[nameof(PandaSettings.DataDirectory)]);
    }

    [Fact]
    public void Save_KeepsWhatTheUserWroteInTheFile()
    {
        using var database = new TemporaryDatabase();
        var filePath = Path.Combine(database.Directory, PandaSettingsFile.FileName);
        File.WriteAllText(filePath, """{ "Panda": { "DataDirectory": "Mes données", "Theme": "light" }, "Autre": 3 }""");
        var store = new PandaSettingsStore(new PandaSettings { Theme = AppThemes.Dark, Language = "en", ActiveMemberId = "abc", Sounds = false }, filePath);

        store.Save();

        var document = JsonNode.Parse(File.ReadAllText(filePath))!.AsObject();
        var section = document[PandaSettings.SectionName]!.AsObject();
        Assert.Equal("Mes données", (string?)section[nameof(PandaSettings.DataDirectory)]);
        Assert.Equal(AppThemes.Dark, (string?)section[nameof(PandaSettings.Theme)]);
        Assert.Equal("en", (string?)section[nameof(PandaSettings.Language)]);
        Assert.Equal("abc", (string?)section[nameof(PandaSettings.ActiveMemberId)]);
        Assert.False((bool?)section[nameof(PandaSettings.Sounds)]);
        Assert.Equal(3, (int?)document["Autre"]);
        Assert.False(section.ContainsKey(nameof(PandaSettings.Demo)));
        Assert.False(section.ContainsKey(nameof(PandaSettings.CaptureDirectory)));
    }

    [Fact]
    public async Task Save_FromSeveralThreads_KeepsAValidFile()
    {
        using var database = new TemporaryDatabase();
        var filePath = Path.Combine(database.Directory, PandaSettingsFile.FileName);
        var store = new PandaSettingsStore(new PandaSettings { Language = "de" }, filePath);

        await Parallel.ForAsync(0, 100, TestContext.Current.CancellationToken, (_, _) =>
        {
            store.Save();
            return ValueTask.CompletedTask;
        });

        Assert.Equal("de", PandaSettingsFile.Load(filePath).Language);
    }

    [Fact]
    public void Load_ReadsBackWhatWasSaved()
    {
        using var database = new TemporaryDatabase();
        var filePath = Path.Combine(database.Directory, PandaSettingsFile.FileName);
        var saved = new PandaSettings
        {
            Language = "de",
            Theme = AppThemes.Dark,
            Sounds = false,
            Animations = false,
            CheckForUpdates = false,
            KeepsBackup = false,
            IsBackupRefused = true,
            IsMemberSettled = true,
            IsMemberUnconfirmed = true,
            ActiveMemberId = "abc",
            CelebratedWeek = "2026-12-21",
        };

        new PandaSettingsStore(saved, filePath).Save();
        var loaded = PandaSettingsFile.Load(filePath);

        Assert.Equal("de", loaded.Language);
        Assert.Equal(AppThemes.Dark, loaded.Theme);
        Assert.False(loaded.Sounds);
        Assert.False(loaded.Animations);
        Assert.False(loaded.CheckForUpdates);
        Assert.False(loaded.KeepsBackup);
        Assert.True(loaded.IsBackupRefused);
        Assert.True(loaded.IsMemberSettled);
        Assert.True(loaded.IsMemberUnconfirmed);
        Assert.Equal("abc", loaded.ActiveMemberId);
        Assert.Equal("2026-12-21", loaded.CelebratedWeek);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas du json")]
    [InlineData("[1, 2]")]
    [InlineData("""{ "Panda": { "Sounds": "oui", "Language": 3 } }""")]
    public void Load_WithoutAUsableFile_GivesTheDefaults(string? content)
    {
        using var database = new TemporaryDatabase();
        var filePath = Path.Combine(database.Directory, PandaSettingsFile.FileName);
        if (content is not null)
        {
            File.WriteAllText(filePath, content);
        }

        var loaded = PandaSettingsFile.Load(filePath);

        Assert.Equal(string.Empty, loaded.Language);
        Assert.Equal(AppThemes.Light, loaded.Theme);
        Assert.True(loaded.Sounds);
        Assert.True(loaded.Animations);
        Assert.True(loaded.CheckForUpdates);
        Assert.True(loaded.KeepsBackup);
        Assert.False(loaded.IsBackupRefused);
    }

    [Fact]
    public void Paths_PutTheDataNextToTheApplicationUnlessAnotherDirectoryIsGiven()
    {
        using var database = new TemporaryDatabase();

        var beside = PandaPaths.FromSettings(new PandaSettings(), database.Directory);
        var relative = PandaPaths.FromSettings(new PandaSettings { DataDirectory = "Données" }, database.Directory);
        var absolute = PandaPaths.FromSettings(new PandaSettings { DataDirectory = Path.Combine(database.Directory, "Ailleurs") }, Path.GetTempPath());

        Assert.Equal(Path.Combine(database.Directory, PandaPaths.DatabaseFileName), beside.DatabasePath);
        Assert.Equal(Path.Combine(database.Directory, "Données", PandaPaths.DatabaseFileName), relative.DatabasePath);
        Assert.Equal(Path.Combine(database.Directory, "Ailleurs", "Sauvegardes"), absolute.BackupsDirectory);

        relative.EnsureDirectoriesExist();

        Assert.True(Directory.Exists(relative.LogsDirectory));
        Assert.True(Directory.Exists(relative.BackupsDirectory));
    }

    [Theory]
    [InlineData("dark", true)]
    [InlineData("Dark", true)]
    [InlineData("light", false)]
    [InlineData("", false)]
    public void IsDark_RecognisesTheDarkTheme(string theme, bool expected) =>
        Assert.Equal(expected, AppThemes.IsDark(theme));

    private static JsonObject ReadSection(string filePath) =>
        JsonNode.Parse(File.ReadAllText(filePath))![PandaSettings.SectionName]!.AsObject();
}
