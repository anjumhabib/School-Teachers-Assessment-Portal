BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215183514_Phase91SecurityHardening'
)
BEGIN
    ALTER TABLE [FileAttachments] ADD [MalwareScanStatus] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215183514_Phase91SecurityHardening'
)
BEGIN
    ALTER TABLE [FileAttachments] ADD [MalwareScannerName] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215183514_Phase91SecurityHardening'
)
BEGIN
    ALTER TABLE [FileAttachments] ADD [ScannedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215183514_Phase91SecurityHardening'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215183514_Phase91SecurityHardening', N'10.0.16');
END;

COMMIT;
GO

