using System.Text.Json.Serialization;

namespace Panda.Core.Catalog;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<CatalogCategory>))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
