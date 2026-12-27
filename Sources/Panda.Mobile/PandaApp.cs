using System.Reflection;

namespace Panda.Mobile;

public static class PandaApp
{
    public const string Name = "Panda";

    public const string Author = "Mathieu Colin";

    private const string SyncServerKey = "PandaSyncServer";

    public static string Copyright { get; } =
        typeof(PandaApp).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? $"© {Author}";

    public static string Version { get; } = ReadVersion();

    public static string SyncServer { get; } =
        typeof(PandaApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadata => metadata.Key == SyncServerKey)?.Value ?? string.Empty;

    private static string ReadVersion()
    {
        var informationalVersion = typeof(PandaApp).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return informationalVersion?.Split('+')[0]
            ?? typeof(PandaApp).Assembly.GetName().Version?.ToString(3)
            ?? "0.0.0";
    }
}
