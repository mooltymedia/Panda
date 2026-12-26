using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Panda.Core.Configuration;

public static class PandaSettingsFile
{
    public const string FileName = "config.json";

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

    public static void SaveUserSettings(string filePath, PandaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Update(filePath, section =>
        {
            section[nameof(PandaSettings.Language)] = settings.Language;
            section[nameof(PandaSettings.Theme)] = settings.Theme;
            section[nameof(PandaSettings.Sounds)] = settings.Sounds;
            section[nameof(PandaSettings.Animations)] = settings.Animations;
            section[nameof(PandaSettings.ActiveMemberId)] = settings.ActiveMemberId;
            section[nameof(PandaSettings.CelebratedWeek)] = settings.CelebratedWeek;
        });
    }

    private static void Update(string filePath, Action<JsonObject> apply)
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

    private static void Write(string filePath, JsonObject document)
    {
        var temporaryPath = $"{filePath}.tmp";
        File.WriteAllText(temporaryPath, document.ToJsonString(SerializerOptions));
        File.Move(temporaryPath, filePath, overwrite: true);
    }
}
