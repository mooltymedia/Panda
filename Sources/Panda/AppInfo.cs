using System.Reflection;
using Panda.Services;

namespace Panda;

public static class AppInfo
{
    public const string Name = "Panda";

    public const string Author = "Mathieu Colin";

    private const string SyncServerKey = "PandaSyncServer";

    private const string InstanceNameKey = "PandaInstanceName";

    public static string Copyright { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? $"© {Author}";

    public static string Version { get; } = ReadVersion();

    public static string Title { get; } = $"{Name} {Version}";

    public static bool HasOwnUpdates { get; } = StorePackage.DataDirectory is null;

    public static string SyncServer { get; } = ReadMetadata(SyncServerKey) ?? string.Empty;

    public static string InstanceName { get; } = ReadMetadata(InstanceNameKey) ?? "MooltyMedia.Panda";

    private static string? ReadMetadata(string key) =>
        typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadata => metadata.Key == key)?.Value;

    private static string ReadVersion()
    {
        var informationalVersion = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return informationalVersion?.Split('+')[0]
            ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3)
            ?? "0.0.0";
    }
}
