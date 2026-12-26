using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Panda.Core.Sync;

public sealed class SyncRecord
{
    public const string Member = "member";

    public const string Category = "category";

    public const string Chore = "chore";

    public const string Tick = "tick";

    public string Entity { get; set; } = string.Empty;

    public string Id { get; set; } = string.Empty;

    public string CreatedAt { get; set; } = string.Empty;

    public string UpdatedAt { get; set; } = string.Empty;

    public string? DeletedAt { get; set; }

    public string? Name { get; set; }

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public string? ColorLight { get; set; }

    public string? CategoryId { get; set; }

    public string? MemberId { get; set; }

    public string? ChoreId { get; set; }

    public string? DoneOn { get; set; }

    public string? DoneAt { get; set; }

    public string? Comment { get; set; }

    public int? Position { get; set; }

    public int? Points { get; set; }

    public bool? IsOptional { get; set; }

    public bool? IsHidden { get; set; }

    public bool? IsCustom { get; set; }

    public static SyncRecord? FromJson(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, SyncJsonContext.Default.SyncRecord);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, SyncJsonContext.Default.SyncRecord);

    internal DateTimeOffset? ReadUpdatedAt() =>
        DateTimeOffset.TryParse(UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
            ? value
            : null;
}

internal sealed class InviteAnswer
{
    public string HouseholdId { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SyncRecord))]
[JsonSerializable(typeof(InviteAnswer))]
internal sealed partial class SyncJsonContext : JsonSerializerContext;