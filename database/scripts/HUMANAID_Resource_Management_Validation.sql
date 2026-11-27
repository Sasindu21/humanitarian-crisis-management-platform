
/*
    Project: HUMANAID
    Module: Database and Resource Management
    Responsibility: Member 3
    Description: Resource, shelter and donation validation
*/

USE [HumanitarianCrisisDB_Test];
GO

IF DB_NAME() <> 'HumanitarianCrisisDB_Test'
BEGIN
    THROW 51000, 'Refusing to run resource validation outside HumanitarianCrisisDB_Test.', 1;
END;
GO

SET NOCOUNT ON;

-- Resource management validation
SELECT
    CheckName,
    RecordsChecked,
    IssueCount,
    CASE
        WHEN IssueCount > 0 THEN 'FAIL'
        WHEN RecordsChecked = 0 THEN 'NO DATA'
        ELSE 'PASS'
    END AS ValidationStatus
FROM
(
    -- 1. Check negative resource stock
    SELECT
        'Negative resource stock' AS CheckName,
        COUNT_BIG(*) AS RecordsChecked,
        COUNT_BIG(CASE
            WHEN QuantityAvailable < 0 THEN 1
        END) AS IssueCount
    FROM dbo.ResourceInventories

    UNION ALL

    -- 2. Check allocation quantities
    SELECT
        'Invalid allocation quantity',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN QuantityAllocated <= 0 THEN 1
        END)
    FROM dbo.ResourceAllocations

    UNION ALL

    -- 3. Check resource request quantities
    SELECT
        'Invalid resource request quantity',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN Quantity <= 0 THEN 1
        END)
    FROM dbo.ResourceRequests

    UNION ALL

    -- 4. Check shelter capacity
    SELECT
        'Invalid shelter capacity',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN Capacity <= 0 THEN 1
        END)
    FROM dbo.Shelters

    UNION ALL

    -- 5. Check shelter occupancy
    SELECT
        'Invalid shelter occupancy',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN Occupied < 0
            OR Occupied > Capacity THEN 1
        END)
    FROM dbo.Shelters

    UNION ALL

    -- 6. Check shelter placement quantities
    SELECT
        'Invalid shelter placement',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN People <= 0 THEN 1
        END)
    FROM dbo.ShelterPlacements

    UNION ALL

    -- 7. Check donation quantities
    SELECT
        'Invalid donation quantity',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN Quantity <= 0 THEN 1
        END)
    FROM dbo.DonationRecords

    UNION ALL

    -- 8. Check donation expenditure amounts
    SELECT
        'Invalid donation expenditure',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN Amount <= 0 THEN 1
        END)
    FROM dbo.DonationExpenditures

    UNION ALL

    -- 9. Check donation campaign dates
    SELECT
        'Invalid donation campaign target or dates',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN EndsAt <= StartsAt
                OR TargetAmount <= 0 THEN 1
        END)
    FROM dbo.DonationCampaigns

    UNION ALL

    -- 10. Check shelter release dates
    SELECT
        'Invalid shelter release date',
        COUNT_BIG(*),
        COUNT_BIG(CASE
            WHEN ReleasedAt < CreatedAt THEN 1
        END)
    FROM dbo.ShelterPlacements

) AS ValidationResults;

-- Resource inventory summary
SELECT
    rt.NameEnglish AS ResourceName,
    rt.UnitOfMeasure,
    COUNT(ri.Id) AS InventoryCount,
    COALESCE(SUM(ri.QuantityAvailable), 0)
        AS TotalAvailable
FROM dbo.ResourceTypes AS rt
LEFT JOIN dbo.ResourceInventories AS ri
    ON rt.Id = ri.ResourceTypeId
GROUP BY
    rt.Id,
    rt.NameEnglish,
    rt.UnitOfMeasure
ORDER BY rt.NameEnglish;

-- Shelter availability summary
SELECT
    Name AS ShelterName,
    District,
    Capacity,
    Occupied,
    Capacity - Occupied AS AvailableSpaces
FROM dbo.Shelters
ORDER BY District, Name;

PRINT 'Resource management validation completed.';
GO
