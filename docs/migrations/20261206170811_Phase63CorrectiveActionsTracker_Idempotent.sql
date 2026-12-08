BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CorrectiveActions]') AND [c].[name] = N'Title');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [CorrectiveActions] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [CorrectiveActions] ALTER COLUMN [Title] nvarchar(250) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CorrectiveActions]') AND [c].[name] = N'LinkedItemReference');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [CorrectiveActions] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [CorrectiveActions] ALTER COLUMN [LinkedItemReference] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CorrectiveActions]') AND [c].[name] = N'Description');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [CorrectiveActions] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [CorrectiveActions] ALTER COLUMN [Description] nvarchar(2000) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CorrectiveActions]') AND [c].[name] = N'CreatedByName');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [CorrectiveActions] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [CorrectiveActions] ALTER COLUMN [CreatedByName] nvarchar(200) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CorrectiveActions]') AND [c].[name] = N'AssignedToName');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [CorrectiveActions] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [CorrectiveActions] ALTER COLUMN [AssignedToName] nvarchar(200) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [AssessmentInstanceId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [ClosureRemarks] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [CriterionId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [ExpectedOutcome] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [LastReturnReason] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [RowVersion] rowversion NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [SubmittedForVerificationAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [VerifiedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [VerifiedByName] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [VerifiedByUserId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD [WasClosedLate] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE TABLE [CorrectiveActionHistories] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CorrectiveActionId] uniqueidentifier NOT NULL,
        [ActorUserId] uniqueidentifier NOT NULL,
        [ActorName] nvarchar(200) NOT NULL,
        [ActorRole] nvarchar(100) NOT NULL,
        [EventType] nvarchar(60) NOT NULL,
        [PreviousStatus] int NULL,
        [NewStatus] int NOT NULL,
        [Remarks] nvarchar(2000) NULL,
        [EvidenceFileId] uniqueidentifier NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CorrectiveActionHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CorrectiveActionHistories_CorrectiveActions_CorrectiveActionId] FOREIGN KEY ([CorrectiveActionId]) REFERENCES [CorrectiveActions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE TABLE [CorrectiveActionUpdates] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CorrectiveActionId] uniqueidentifier NOT NULL,
        [AuthorUserId] uniqueidentifier NOT NULL,
        [AuthorName] nvarchar(200) NOT NULL,
        [AuthorRole] nvarchar(100) NOT NULL,
        [UpdateType] int NOT NULL,
        [Notes] nvarchar(2000) NOT NULL,
        [EvidenceFileId] uniqueidentifier NULL,
        [EvidenceFileName] nvarchar(260) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CorrectiveActionUpdates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CorrectiveActionUpdates_CorrectiveActions_CorrectiveActionId] FOREIGN KEY ([CorrectiveActionId]) REFERENCES [CorrectiveActions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActions_AssessmentInstanceId] ON [CorrectiveActions] ([AssessmentInstanceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActions_CriterionId] ON [CorrectiveActions] ([CriterionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActions_TenantId_AssessmentInstanceId] ON [CorrectiveActions] ([TenantId], [AssessmentInstanceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActions_TenantId_AssignedToUserId_Status] ON [CorrectiveActions] ([TenantId], [AssignedToUserId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActions_TenantId_SchoolId_BranchId_Status] ON [CorrectiveActions] ([TenantId], [SchoolId], [BranchId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActionHistories_CorrectiveActionId_OccurredAtUtc] ON [CorrectiveActionHistories] ([CorrectiveActionId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    CREATE INDEX [IX_CorrectiveActionUpdates_CorrectiveActionId_CreatedAtUtc] ON [CorrectiveActionUpdates] ([CorrectiveActionId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD CONSTRAINT [FK_CorrectiveActions_AssessmentInstances_AssessmentInstanceId] FOREIGN KEY ([AssessmentInstanceId]) REFERENCES [AssessmentInstances] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    ALTER TABLE [CorrectiveActions] ADD CONSTRAINT [FK_CorrectiveActions_TemplateCriteria_CriterionId] FOREIGN KEY ([CriterionId]) REFERENCES [TemplateCriteria] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206170811_Phase63CorrectiveActionsTracker'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206170811_Phase63CorrectiveActionsTracker', N'10.0.15');
END;

COMMIT;
GO

