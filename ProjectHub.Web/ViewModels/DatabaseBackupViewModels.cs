namespace ProjectHub.Web.ViewModels;

public sealed record DatabaseBackupFileViewModel(string FileName, long SizeBytes, DateTimeOffset CreatedAt);

public sealed record DatabaseBackupPageViewModel(
    string DatabaseName,
    string? BackupDirectory,
    bool CanListBackups,
    IReadOnlyList<DatabaseBackupFileViewModel> Backups);
