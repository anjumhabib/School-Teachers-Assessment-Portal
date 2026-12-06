BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [Schools] ADD [ObservationReleaseMode] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [AcknowledgedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [AcknowledgedByUserId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [IsReleased] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [ReleasePolicySnapshot] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [ReleasedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [ReleasedByUserId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [TeacherReflectionNotes] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    CREATE INDEX [IX_AssessmentInstances_TenantId_TargetType_Status_IsReleased_TargetId] ON [AssessmentInstances] ([TenantId], [TargetType], [Status], [IsReleased], [TargetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN

                    UPDATE [AssessmentInstances]
                    SET [IsReleased] = 1
                    WHERE [Status] = 4 AND [TargetType] = 1 AND [IsReleased] = 0;
                
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205085216_Phase62ObservationReleaseAndFeedback'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205085216_Phase62ObservationReleaseAndFeedback', N'10.0.15');
END;

COMMIT;
GO

