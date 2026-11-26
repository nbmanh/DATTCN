/* SQL Server Agent job step; thay thư mục theo máy chủ SQL. */
DECLARE @DatabaseName sysname = N'ProjectHub';
DECLARE @BackupDirectory nvarchar(3000) = N'D:\SQLBackups\';
DECLARE @FileName nvarchar(4000) = @BackupDirectory + @DatabaseName + N'_' +
    REPLACE(REPLACE(REPLACE(CONVERT(nvarchar(19), GETDATE(), 126), N':', N''), N'-', N''), N'T', N'_') + N'.bak';
DECLARE @Sql nvarchar(max) = N'BACKUP DATABASE ' + QUOTENAME(@DatabaseName) +
    N' TO DISK = N''' + REPLACE(@FileName, N'''', N'''''') +
    N''' WITH INIT, COMPRESSION, CHECKSUM, STATS = 10;';
EXEC sys.sp_executesql @Sql;

SET @Sql = N'RESTORE VERIFYONLY FROM DISK = N''' + REPLACE(@FileName, N'''', N'''''') +
    N''' WITH CHECKSUM;';
EXEC sys.sp_executesql @Sql;
