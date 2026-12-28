namespace Panda.Core.Cloud;

public enum CloudBackupSaveResult
{
    Saved,
    Unchanged,
    NothingToSave,
    TooLarge,
    Unsupported,
    TurnedOff,
}
