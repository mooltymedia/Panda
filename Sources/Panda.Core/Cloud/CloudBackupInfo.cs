namespace Panda.Core.Cloud;

public sealed record CloudBackupInfo(
    DateTimeOffset SavedAt,
    int SchemaVersion,
    IReadOnlyList<string> Members,
    int TickCount,
    string ActiveMemberId,
    bool WasShared,
    bool KeepsLink,
    string Fingerprint);
