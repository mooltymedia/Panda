using Panda.Core.Localization;

namespace Panda.Core.Catalog;

public sealed class LocalizedText
{
    public required string Fr { get; init; }

    public required string En { get; init; }

    public string In(string? language) =>
        string.Equals(language, AppLanguages.English, StringComparison.OrdinalIgnoreCase) ? En : Fr;
}
