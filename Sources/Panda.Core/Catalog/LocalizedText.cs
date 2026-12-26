using Panda.Core.Localization;

namespace Panda.Core.Catalog;

public sealed class LocalizedText : Dictionary<string, string>
{
    public LocalizedText()
        : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    public string In(string? language)
    {
        if (language is not null && TryGetValue(language.Trim(), out var text) && !string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        return TryGetValue(AppLanguages.French, out var fallback) ? fallback : string.Empty;
    }
}