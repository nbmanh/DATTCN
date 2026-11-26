using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Services;

public sealed class DatabaseBackupService(IConfiguration configuration, AppDbContext db)
{
    private string ConnectionString => configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Chưa cấu hình kết nối cơ sở dữ liệu.");

    private string DatabaseName => new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;

    public async Task<DatabaseBackupPageViewModel> GetPageAsync(CancellationToken ct)
    {
        var directory = await GetBackupDirectoryAsync(ct);
        var canList = Directory.Exists(directory);
        var backups = canList
            ? Directory.EnumerateFiles(directory, $"{SafeDatabaseName()}-*.bak")
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(100)
                .Select(file => new DatabaseBackupFileViewModel(
                    file.Name,
                    file.Length,
                    new DateTimeOffset(file.LastWriteTimeUtc)))
                .ToList()
            : [];
        return new DatabaseBackupPageViewModel(DatabaseName, directory, canList, backups);
    }

    public async Task<DatabaseBackupFileViewModel> CreateAsync(CancellationToken ct)
    {
        var directory = await GetBackupDirectoryAsync(ct);
        Directory.CreateDirectory(directory);
        var fileName = $"{SafeDatabaseName()}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak";
        var path = Path.Combine(directory, fileName);
        await ExecuteCurrentDatabaseCommandAsync(
            $"BACKUP DATABASE {QuoteIdentifier(DatabaseName)} TO DISK = @path WITH COPY_ONLY, CHECKSUM;",
            path,
            ct);
        await VerifyPathAsync(path, ct);
        var file = new FileInfo(path);
        return new DatabaseBackupFileViewModel(file.Name, file.Length, new DateTimeOffset(file.LastWriteTimeUtc));
    }

    public async Task VerifyAsync(string fileName, CancellationToken ct)
    {
        var path = await GetBackupPathAsync(fileName, ct);
        await VerifyPathAsync(path, ct);
    }

    public async Task<DatabaseBackupFileViewModel> RestoreAsync(string fileName, CancellationToken ct)
    {
        var path = await GetBackupPathAsync(fileName, ct);
        await VerifyPathAsync(path, ct);
        var safetyBackup = await CreateAsync(ct);
        var database = QuoteIdentifier(DatabaseName);
        var builder = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = "master",
            Pooling = false
        };

        await using (var connection = new SqlConnection(builder.ConnectionString))
        {
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 0;
            command.CommandText = $"ALTER DATABASE {database} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;";
            await command.ExecuteNonQueryAsync(ct);
            command.Parameters.Add(new SqlParameter("@path", System.Data.SqlDbType.NVarChar, 4000) { Value = path });
            try
            {
                command.CommandText = $"RESTORE DATABASE {database} FROM DISK = @path WITH REPLACE, CHECKSUM, RECOVERY;";
                await command.ExecuteNonQueryAsync(ct);
            }
            finally
            {
                command.Parameters.Clear();
                command.CommandText = $"ALTER DATABASE {database} SET MULTI_USER;";
                try { await command.ExecuteNonQueryAsync(CancellationToken.None); }
                catch (SqlException) { }
            }
        }

        SqlConnection.ClearAllPools();
        db.ChangeTracker.Clear();
        await db.Database.MigrateAsync(ct);
        return safetyBackup;
    }

    private async Task VerifyPathAsync(string path, CancellationToken ct)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);
        await using var header = connection.CreateCommand();
        header.CommandText = "RESTORE HEADERONLY FROM DISK = @path;";
        header.Parameters.Add(new SqlParameter("@path", System.Data.SqlDbType.NVarChar, 4000) { Value = path });
        await using (var reader = await header.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                throw new InvalidDataException("Tệp sao lưu không có thông tin hợp lệ.");
            var sourceDatabase = Convert.ToString(reader["DatabaseName"]);
            var backupType = Convert.ToInt32(reader["BackupType"]);
            if (!string.Equals(sourceDatabase, DatabaseName, StringComparison.OrdinalIgnoreCase) || backupType != 1)
                throw new InvalidDataException("Tệp không phải bản sao lưu đầy đủ của cơ sở dữ liệu hiện tại.");
        }

        await using var verify = connection.CreateCommand();
        verify.CommandTimeout = 0;
        verify.CommandText = "RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM;";
        verify.Parameters.Add(new SqlParameter("@path", System.Data.SqlDbType.NVarChar, 4000) { Value = path });
        await verify.ExecuteNonQueryAsync(ct);
    }

    private async Task ExecuteCurrentDatabaseCommandAsync(string sql, string path, CancellationToken ct)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 0;
        command.CommandText = sql;
        command.Parameters.Add(new SqlParameter("@path", System.Data.SqlDbType.NVarChar, 4000) { Value = path });
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<string> GetBackupPathAsync(string fileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(fileName)
            || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
            || !fileName.StartsWith(SafeDatabaseName() + "-", StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Tên tệp sao lưu không hợp lệ.");

        var directory = await GetBackupDirectoryAsync(ct);
        var path = Path.GetFullPath(Path.Combine(directory, fileName));
        if (!File.Exists(path)) throw new FileNotFoundException("Không tìm thấy tệp sao lưu đã chọn.");
        return path;
    }

    private async Task<string> GetBackupDirectoryAsync(CancellationToken ct)
    {
        var configured = configuration["DatabaseOperations:BackupDirectory"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultBackupPath'));";
        var directory = Convert.ToString(await command.ExecuteScalarAsync(ct));
        if (string.IsNullOrWhiteSpace(directory))
            throw new InvalidOperationException("Hãy cấu hình thư mục sao lưu SQL Server.");
        return Path.GetFullPath(directory);
    }

    private string SafeDatabaseName() => string.Concat(DatabaseName.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '_'));

    private static string QuoteIdentifier(string identifier) => $"[{identifier.Replace("]", "]]", StringComparison.Ordinal)}]";
}
