using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Panda.Core.Configuration;

public static class PandaSettingsFile
{
    public const string FileName = "config.json";

    private static readonly Lock Gate = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool EnsureExists(string filePath, bool includeDataDirectory = true)
    {
        if (File.Exists(filePath))
        {
            return false;
        }

        var document = new JsonObject { [PandaSettings.SectionName] = new JsonObject() };
        Write(filePath, document);
        SaveUserSettings(filePath, new PandaSettings());

        if (includeDataDirectory)
        {
            Update(filePath, section => section[nameof(PandaSettings.DataDirectory)] = string.Empty);
        }

        return true;
    }

    public static PandaSettings Load(string filePath)
    {
        var settings = new PandaSettings();
        if (!File.Exists(filePath))
        {
            return settings;
        }

        JsonNode? document;
        try
        {
            document = JsonNode.Parse(File.ReadAllText(filePath));
        }
        catch (JsonException)
        {
            return settings;
        }

        if (document is not JsonObject root || root[PandaSettings.SectionName] is not JsonObject section)
        {
            return settings;
        }

        settings.Language = ReadText(section, nameof(PandaSettings.Language), settings.Language);
        settings.Theme = ReadText(section, nameof(PandaSettings.Theme), settings.Theme);
        settings.Sounds = ReadFlag(section, nameof(PandaSettings.Sounds), settings.Sounds);
        settings.Animations = ReadFlag(section, nameof(PandaSettings.Animations), settings.Animations);
        settings.CheckForUpdates = ReadFlag(section, nameof(PandaSettings.CheckForUpdates), settings.CheckForUpdates);
        settings.KeepsBackup = ReadFlag(section, nameof(PandaSettings.KeepsBackup), settings.KeepsBackup);
        settings.IsBackupRefused = ReadFlag(section, nameof(PandaSettings.IsBackupRefused), settings.IsBackupRefused);
        settings.ActiveMemberId = ReadText(section, nameof(PandaSettings.ActiveMemberId), settings.ActiveMemberId);
        settings.IsMemberSettled = ReadFlag(section, nameof(PandaSettings.IsMemberSettled), settings.IsMemberSettled);
        settings.IsMemberUnconfirmed = ReadFlag(section, nameof(PandaSettings.IsMemberUnconfirmed), settings.IsMemberUnconfirmed);
        settings.CelebratedWeek = ReadText(section, nameof(PandaSettings.CelebratedWeek), settings.CelebratedWeek);
        return settings;
    }

    public static void SaveUserSettings(string filePath, PandaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Update(filePath, section =>
        {
            section[nameof(PandaSettings.Language)] = settings.Language;
            section[nameof(PandaSettings.Theme)] = settings.Theme;
            section[nameof(PandaSettings.Sounds)] = settings.Sounds;
            section[nameof(PandaSettings.Animations)] = settings.Animations;
            section[nameof(PandaSettings.CheckForUpdates)] = settings.CheckForUpdates;
            section[nameof(PandaSettings.KeepsBackup)] = settings.KeepsBackup;
            section[nameof(PandaSettings.IsBackupRefused)] = settings.IsBackupRefused;
            section[nameof(PandaSettings.ActiveMemberId)] = settings.ActiveMemberId;
            section[nameof(PandaSettings.IsMemberSettled)] = settings.IsMemberSettled;
            section[nameof(PandaSettings.IsMemberUnconfirmed)] = settings.IsMemberUnconfirmed;
            section[nameof(PandaSettings.CelebratedWeek)] = settings.CelebratedWeek;
        });
    }

    private static string ReadText(JsonObject section, string name, string fallback) =>
        section[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : fallback;

    private static bool ReadFlag(JsonObject section, string name, bool fallback) =>
        section[name] is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : fallback;

    private static void Update(string filePath, Action<JsonObject> apply)
    {
        lock (Gate)
        {
            var document = File.Exists(filePath)
                ? JsonNode.Parse(File.ReadAllText(filePath)) as JsonObject ?? []
                : [];

            if (document[PandaSettings.SectionName] is not JsonObject section)
            {
                section = [];
                document[PandaSettings.SectionName] = section;
            }

            apply(section);
            Write(filePath, document);
        }
    }

    private static void Write(string filePath, JsonObject document)
    {
        var temporaryPath = $"{filePath}.tmp";
        File.WriteAllText(temporaryPath, document.ToJsonString(SerializerOptions));
        File.Move(temporaryPath, filePath, overwrite: true);
    }
}
