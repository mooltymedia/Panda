namespace Panda.Core.Household;

public sealed record MemberColor(string Key, string Main, string Light, string Dark);

public static class MemberColors
{
    public const string Bamboo = "bamboo";
    public const string Mandarin = "mandarin";
    public const string Raspberry = "raspberry";
    public const string Lagoon = "lagoon";
    public const string Lilac = "lilac";
    public const string Sun = "sun";

    public static IReadOnlyList<MemberColor> All { get; } =
    [
        new(Bamboo, "#2FA872", "#C9F5D3", "#1F8257"),
        new(Mandarin, "#FF8A3C", "#FFE3C2", "#D9661B"),
        new(Raspberry, "#F2557A", "#FFD5DE", "#C73A5D"),
        new(Lagoon, "#2D9CFF", "#CDEBFF", "#1B77CC"),
        new(Lilac, "#A964E8", "#EBD8FF", "#8443BF"),
        new(Sun, "#F5B400", "#FFF1BD", "#C48D00"),
    ];

    public static bool IsKnown(string? key) => All.Any(color => string.Equals(color.Key, key, StringComparison.Ordinal));

    public static MemberColor Find(string? key) =>
        All.FirstOrDefault(color => string.Equals(color.Key, key, StringComparison.Ordinal)) ?? All[0];

    public static string FirstFree(IEnumerable<string> usedKeys)
    {
        ArgumentNullException.ThrowIfNull(usedKeys);

        var used = usedKeys.ToHashSet(StringComparer.Ordinal);
        return (All.FirstOrDefault(color => !used.Contains(color.Key)) ?? All[0]).Key;
    }
}
