namespace Panda.Core.Cloud;

public sealed record Installation(string Id, bool IsNew)
{
    public const string FileName = "installation.txt";

    public static Installation Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (File.Exists(path) && File.ReadAllText(path).Trim() is { Length: > 0 } known)
        {
            return new Installation(known, false);
        }

        var id = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, id);
        return new Installation(id, true);
    }
}
