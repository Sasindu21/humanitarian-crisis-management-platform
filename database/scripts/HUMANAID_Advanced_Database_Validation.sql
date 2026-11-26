
/*
    Project: HUMANAID
    Module: Database and Resource Management
    Responsibility: Member 3
    Description: Advanced database structure validation
*/

USE [HumanitarianCrisisDB_Test];
GO

IF DB_NAME() <> 'HumanitarianCrisisDB_Test'
BEGIN
    THROW 51000, 'Refusing to run database validation outside HumanitarianCrisisDB_Test.', 1;
END;
GO

SET NOCOUNT ON;

-- 1. Database summary
SELECT
    DB_NAME() AS DatabaseName,
    (SELECT COUNT(*) FROM sys.tables) AS TotalTables,
    (SELECT COUNT(*) FROM sys.key_constraints
        WHERE type = 'PK') AS PrimaryKeys,
    (SELECT COUNT(*) FROM sys.foreign_keys) AS ForeignKeys,
    (SELECT COUNT(*) FROM sys.check_constraints) AS CheckConstraints,
    (SELECT COUNT(*) FROM sys.indexes
        WHERE object_id IN (SELECT object_id FROM sys.tables)
        AND index_id > 0) AS TotalIndexes,
    (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory)
        AS AppliedMigrations;

-- 2. Database validation checks
SELECT
    CheckName,
    IssueCount,
    CASE
        WHEN IssueCount = 0 THEN 'PASS'
        ELSE 'FAIL'
    END AS ValidationStatus
FROM
(
    SELECT
        'Tables without primary keys' AS CheckName,
        COUNT(*) AS IssueCount
    FROM sys.tables AS t
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM sys.key_constraints AS k
        WHERE k.parent_object_id = t.object_id
        AND k.type = 'PK'
    )

    UNION ALL

    SELECT
        'Disabled foreign keys',
        COUNT(*)
    FROM sys.foreign_keys
    WHERE is_disabled = 1

    UNION ALL

    SELECT
        'Untrusted foreign keys',
        COUNT(*)
    FROM sys.foreign_keys
    WHERE is_not_trusted = 1

    UNION ALL

    SELECT
        'Disabled check constraints',
        COUNT(*)
    FROM sys.check_constraints
    WHERE is_disabled = 1

    UNION ALL

    SELECT
        'Untrusted check constraints',
        COUNT(*)
    FROM sys.check_constraints
    WHERE is_not_trusted = 1

    UNION ALL

    SELECT
        'Disabled indexes',
        COUNT(*)
    FROM sys.indexes
    WHERE is_disabled = 1
    AND object_id IN
        (SELECT object_id FROM sys.tables)

    UNION ALL

    SELECT
        'Expected latest migration missing or not latest',
        CASE WHEN EXISTS
        (
            SELECT 1
            FROM dbo.__EFMigrationsHistory
            WHERE MigrationId =
            '20261126190729_AddOfficialProvinceDistrictNames'
        )
        AND
        (
            SELECT MAX(MigrationId)
            FROM dbo.__EFMigrationsHistory
        ) = '20261126190729_AddOfficialProvinceDistrictNames'
        THEN 0 ELSE 1 END

) AS ValidationResults;

-- 3. Migration history
SELECT
    MigrationId,
    ProductVersion
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;

PRINT 'Database validation completed.';
GO
