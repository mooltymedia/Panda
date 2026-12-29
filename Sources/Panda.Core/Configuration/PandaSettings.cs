namespace Panda.Core.Configuration;

public sealed class PandaSettings
{
    public const string SectionName = "Panda";

    public string Language { get; set; } = string.Empty;

    public string DataDirectory { get; set; } = string.Empty;

    public string BackupDirectory { get; set; } = string.Empty;

    public bool KeepsBackup { get; set; } = true;

    public bool IsBackupRefused { get; set; }

    public string Theme { get; set; } = AppThemes.Light;

    public bool Sounds { get; set; } = true;

    public bool Animations { get; set; } = true;

    public bool CheckForUpdates { get; set; } = true;

    public string ActiveMemberId { get; set; } = string.Empty;

    public bool IsMemberSettled { get; set; }

    public bool IsMemberUnconfirmed { get; set; }

    public string CelebratedWeek { get; set; } = string.Empty;

    public string SyncServer { get; set; } = string.Empty;

    public bool Demo { get; set; }

    public string CaptureDirectory { get; set; } = string.Empty;
}
