namespace Panda.Core.Updates;

public static class InstallationKinds
{
    public static InstallationKind? Detect(string applicationDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);

        if (File.Exists(Path.Combine(applicationDirectory, "Panda.dll")))
        {
            return null;
        }

        if (Directory.EnumerateFiles(applicationDirectory, "unins???.exe").Any())
        {
            return InstallationKind.Setup;
        }

        return File.Exists(Path.Combine(applicationDirectory, "wpfgfx_cor3.dll"))
            ? InstallationKind.PortableWithRuntime
            : InstallationKind.PortableWithoutRuntime;
    }

    public static string FileName(this InstallationKind kind, Version version) => kind switch
    {
        InstallationKind.Setup => $"Panda-{version}-setup.exe",
        InstallationKind.PortableWithRuntime => $"Panda-{version}-portable.zip",
        InstallationKind.PortableWithoutRuntime => $"Panda-{version}-portable-no-dotnet.zip",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
