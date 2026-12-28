namespace Panda.Core.Cloud;

public enum CloudBackupPlace
{
    ICloud,
    Documents,
}

public sealed record CloudBackupOptions(CloudBackupPlace Place, string InstallationId, string WorkDirectory)
{
    private const int ICloudCapacity = 1_000_000;

    private const int DocumentsCapacity = 50_000_000;

    public bool KeepsLink => Place == CloudBackupPlace.ICloud;

    public bool IsEncrypted => Place == CloudBackupPlace.ICloud;

    public int Capacity { get; init; } = Place == CloudBackupPlace.ICloud ? ICloudCapacity : DocumentsCapacity;
}
