BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TeacherForms]') AND [c].[name] = N'Status');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [TeacherForms] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [TeacherForms] ALTER COLUMN [Status] nvarchar(450) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_UserScopeGrants_Tenant_User_Active] ON [UserScopeGrants] ([TenantId], [UserId], [IsActive]) INCLUDE ([SchoolId], [BranchId], [EffectiveFromUtc], [EffectiveToUtc], [Role]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_TeacherForms_Tenant_School_Branch_Status_DueDate] ON [TeacherForms] ([TenantId], [SchoolId], [BranchId], [Status], [DueDate]) INCLUDE ([TeacherUserId], [FormDate], [AcademicSessionId], [CreatedAtUtc]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_TaskOccurrences_Tenant_Assignee_Status_DueDate] ON [TaskOccurrences] ([TenantId], [AssigneeUserId], [Status], [DueDate]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_TaskOccurrences_Tenant_School_Branch_ScheduledDate] ON [TaskOccurrences] ([TenantId], [SchoolId], [BranchId], [ScheduledDate]) INCLUDE ([Status], [DueDate], [AssigneeUserId], [TargetType], [AcademicSessionId], [GradeClassId], [ClassSectionId], [SubjectId]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_AssessmentInstances_Tenant_Evaluator_Status] ON [AssessmentInstances] ([TenantId], [EvaluatorUserId], [Status]) INCLUDE ([TaskOccurrenceId], [SchoolId], [BranchId], [NormalizedPercentage], [SubmittedAtUtc]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_AssessmentInstances_Tenant_School_Branch_Status] ON [AssessmentInstances] ([TenantId], [SchoolId], [BranchId], [Status]) INCLUDE ([TaskOccurrenceId], [TargetType], [TargetId], [EvaluatorUserId], [NormalizedPercentage], [IsReleased], [AcknowledgedAtUtc], [SubmittedAtUtc], [RequiredApprovalTiers], [CurrentApprovalTier], [AcademicSessionId], [ClassSectionId], [SubjectId]) WHERE [IsDeleted] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    CREATE INDEX [IX_AssessmentApprovalHistories_Tenant_Decision_DecidedAtUtc] ON [AssessmentApprovalHistories] ([TenantId], [Decision], [NextStatus], [DecidedAtUtc]) INCLUDE ([AssessmentInstanceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216082928_Phase92PerformanceIndexes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216082928_Phase92PerformanceIndexes', N'10.0.16');
END;

COMMIT;
GO

