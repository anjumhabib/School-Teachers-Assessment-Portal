BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    ALTER TABLE [Schools] ADD [ApprovalMode] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [ApprovalPolicySnapshot] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [CurrentApprovalTier] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    ALTER TABLE [AssessmentInstances] ADD [RequiredApprovalTiers] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    CREATE TABLE [AssessmentApprovalHistories] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [AssessmentInstanceId] uniqueidentifier NOT NULL,
        [ApprovalTier] int NOT NULL,
        [ReviewerUserId] uniqueidentifier NOT NULL,
        [ReviewerName] nvarchar(200) NOT NULL,
        [ReviewerRole] nvarchar(100) NOT NULL,
        [Decision] int NOT NULL,
        [Remarks] nvarchar(max) NULL,
        [PreviousStatus] int NOT NULL,
        [NextStatus] int NOT NULL,
        [PreviousTier] int NOT NULL,
        [NextTier] int NOT NULL,
        [DecidedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AssessmentApprovalHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AssessmentApprovalHistories_AssessmentInstances_AssessmentInstanceId] FOREIGN KEY ([AssessmentInstanceId]) REFERENCES [AssessmentInstances] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    CREATE INDEX [IX_AssessmentApprovalHistories_AssessmentInstanceId_DecidedAtUtc] ON [AssessmentApprovalHistories] ([AssessmentInstanceId], [DecidedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203190722_Phase6MultiTierApproval'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203190722_Phase6MultiTierApproval', N'10.0.15');
END;

COMMIT;
GO

