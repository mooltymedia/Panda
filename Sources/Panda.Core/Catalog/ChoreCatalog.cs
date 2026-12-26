using System.Text.Json;

namespace Panda.Core.Catalog;

public sealed class ChoreCatalog
{
    public const int MinPoints = 1;
    public const int MaxPoints = 10;

    private const string ResourceName = "Panda.Core.Catalog.catalog.json";

    private static readonly Lazy<ChoreCatalog> EmbeddedCatalog = new(LoadEmbedded);

    private readonly Dictionary<string, CatalogCategory> _categories;
    private readonly Dictionary<string, CatalogChore> _chores;

    public ChoreCatalog(IReadOnlyList<CatalogCategory> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);

        Categories = categories;
        _categories = categories.ToDictionary(category => category.Id, StringComparer.Ordinal);
        _chores = categories.SelectMany(category => category.Chores).ToDictionary(chore => chore.Id, StringComparer.Ordinal);
    }

    public static ChoreCatalog Embedded => EmbeddedCatalog.Value;

    public IReadOnlyList<CatalogCategory> Categories { get; }

    public string? FindCategoryName(string categoryId, string? language) =>
        _categories.TryGetValue(categoryId, out var category) ? category.Name.In(language) : null;

    public string? FindChoreName(string choreId, string? language) =>
        _chores.TryGetValue(choreId, out var chore) ? chore.Name.In(language) : null;

    private static ChoreCatalog LoadEmbedded()
    {
        using var stream = typeof(ChoreCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");

        var categories = JsonSerializer.Deserialize(stream, CatalogJsonContext.Default.ListCatalogCategory)
            ?? throw new InvalidOperationException("The embedded chore catalog is empty.");

        return new ChoreCatalog(categories);
    }
}
