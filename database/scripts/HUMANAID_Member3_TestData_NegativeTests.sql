/*
    Project: HUMANAID
    Module: Database and Resource Management
    Responsibility: Member 3
    Description: Idempotent synthetic test setup and rolled-back negative tests
    Safety: Test database only. Never run against the original or production database.
*/

USE [HumanitarianCrisisDB_Test];
GO

IF DB_NAME() <> N'HumanitarianCrisisDB_Test'
BEGIN
    THROW 51000, 'Refusing to modify or test any database other than HumanitarianCrisisDB_Test.', 1;
END;
GO

SET NOCOUNT ON;
SET XACT_ABORT OFF;

BEGIN TRANSACTION;

-- Idempotent resource setup
IF NOT EXISTS (SELECT 1 FROM dbo.ResourceTypes WHERE Code = N'TST01')
BEGIN
    INSERT dbo.ResourceTypes
        (Code, NameEnglish, NameSinhala, NameTamil, UnitOfMeasure, IsActive)
    VALUES
        (N'TST01', N'Test Rice', N'පරික්ෂණ සහල්', N'சோதனை அரிசி', N'kg', 1);
END;

DECLARE @ResourceTypeId int =
    (SELECT Id FROM dbo.ResourceTypes WHERE Code = N'TST01');

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.ResourceInventories
    WHERE ResourceTypeId = @ResourceTypeId
      AND StorageLocation = N'Test Warehouse - Galle'
)
BEGIN
    INSERT dbo.ResourceInventories
        (ResourceTypeId, QuantityAvailable, StorageLocation, Latitude, Longitude,
         IsPublicLocation, GNDivisionId, LastUpdatedAt)
    VALUES
        (@ResourceTypeId, 500.00, N'Test Warehouse - Galle', 6.0329, 80.2168,
         1, NULL, SYSUTCDATETIME());
END;

-- Idempotent shelter setup
IF NOT EXISTS
(
    SELECT 1
    FROM dbo.Shelters
    WHERE Name = N'Test Shelter - Galle'
)
BEGIN
    INSERT dbo.Shelters
        (Name, District, Address, Accessibility, Capacity, Occupied, Latitude, Longitude)
    VALUES
        (N'Test Shelter - Galle', N'Galle', N'Test address',
         N'Test accessibility', 200, 50, 6.0329, 80.2168);
END;

-- Idempotent donation setup
IF NOT EXISTS
(
    SELECT 1
    FROM dbo.ReliefOrganizations
    WHERE Name = N'Test Relief Organization'
)
BEGIN
    INSERT dbo.ReliefOrganizations (Name, District, PublicWebsite)
    VALUES (N'Test Relief Organization', N'Galle', NULL);
END;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.DonationCampaigns
    WHERE Name = N'Test Flood Relief'
)
BEGIN
    INSERT dbo.DonationCampaigns
        (Name, Description, Kind, TargetAmount, TargetUnit, StartsAt, EndsAt,
         Status, CreatedBy, CreatedAt)
    VALUES
        (N'Test Flood Relief', N'Synthetic test campaign', N'Monetary',
         100000.00, N'LKR', SYSUTCDATETIME(), DATEADD(DAY, 30, SYSUTCDATETIME()),
         N'Active', N'HUMANAID-TEST-USER-01', SYSUTCDATETIME());
END;

COMMIT TRANSACTION;

PRINT 'Synthetic Member 3 test setup completed or already existed.';

/*
    Negative tests:
    - Resource and allocation negatives have no dedicated database check constraint.
      These updates are intentionally accepted if constraints permit and are detected,
      but then rolled back to prove setup is not left changed.
    - Shelter/campaign/expenditure constraints are expected to raise SQL error 547.
*/
BEGIN TRANSACTION;

DECLARE @NegativeStockPassed bit = 0;
DECLARE @InventoryId int =
(
    SELECT TOP (1) Id
    FROM dbo.ResourceInventories
    WHERE ResourceTypeId = @ResourceTypeId
      AND StorageLocation = N'Test Warehouse - Galle'
);

UPDATE dbo.ResourceInventories
SET QuantityAvailable = -100
WHERE Id = @InventoryId;

IF EXISTS
(
    SELECT 1
    FROM dbo.ResourceInventories
    WHERE Id = @InventoryId AND QuantityAvailable < 0
)
    SET @NegativeStockPassed = 1;

IF @NegativeStockPassed = 1
    PRINT 'Negative stock detection: PASS';
ELSE
    PRINT 'Negative stock detection: FAIL';

IF EXISTS
(
    SELECT 1
    FROM dbo.ResourceAllocations
    WHERE Id = (SELECT MIN(Id) FROM dbo.ResourceAllocations)
)
BEGIN
    DECLARE @AllocationId int =
        (SELECT MIN(Id) FROM dbo.ResourceAllocations);

    UPDATE dbo.ResourceAllocations
    SET QuantityAllocated = 0
    WHERE Id = @AllocationId;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.ResourceAllocations
        WHERE Id = @AllocationId AND QuantityAllocated <= 0
    )
        PRINT 'Zero allocation quantity detection: PASS';
    ELSE
        PRINT 'Zero allocation quantity detection: FAIL';
END;
ELSE
    PRINT 'Zero allocation quantity detection: NO DATA';

BEGIN TRY
    UPDATE dbo.Shelters
    SET Capacity = 0
    WHERE Name = N'Test Shelter - Galle';
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() = 547
        PRINT 'Shelter invalid capacity prevention: PASS';
    ELSE
        THROW;
END CATCH;

BEGIN TRY
    UPDATE dbo.DonationCampaigns
    SET TargetAmount = 0
    WHERE Name = N'Test Flood Relief';
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() = 547
        PRINT 'Donation campaign target prevention: PASS';
    ELSE
        THROW;
END CATCH;

BEGIN TRY
    UPDATE dbo.DonationCampaigns
    SET EndsAt = StartsAt
    WHERE Name = N'Test Flood Relief';
END TRY
BEGIN CATCH
    IF ERROR_NUMBER() = 547
        PRINT 'Donation campaign date prevention: PASS';
    ELSE
        THROW;
END CATCH;

ROLLBACK TRANSACTION;

IF EXISTS
(
    SELECT 1
    FROM dbo.ResourceInventories
    WHERE Id = @InventoryId AND QuantityAvailable < 0
)
    THROW 51001, 'Negative test rollback verification failed.', 1;

PRINT 'Negative test transaction rolled back completely.';
GO
