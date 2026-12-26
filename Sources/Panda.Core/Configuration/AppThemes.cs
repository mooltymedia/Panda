namespace Panda.Core.Configuration;

public static class AppThemes
{
    public const string Light = "light";
    public const string Dark = "dark";

    public static bool IsDark(string? theme) => string.Equals(theme?.Trim(), Dark, StringComparison.OrdinalIgnoreCase);
}
