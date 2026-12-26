using System.Reflection;

namespace Panda;

public static class AppInfo
{
    public const string Name = "Panda";

    public static string Version { get; } = ReadVersion();

    public static string Title { get; } = Name;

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
