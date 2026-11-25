-- HUMANAID SQL Server schema-only reference, generated from the final EF Core model.
-- Includes the EF migration-history table definition but no migration or application data.
-- EF Core migrations are authoritative. Do not execute this reference for database setup.
CREATE TABLE [__EFMigrationsHistory] (
    [MigrationId] nvarchar(150) NOT NULL,
    [ProductVersion] nvarchar(32) NOT NULL,
    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
);
GO

CREATE TABLE [AspNetRoles] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetUsers] (
    [Id] nvarchar(450) NOT NULL,
    [FullName] nvarchar(150) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [CaseNotifications] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [EmergencyRequestId] int NOT NULL,
    [Message] nvarchar(220) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReadAt] datetimeoffset NULL,
    CONSTRAINT [PK_CaseNotifications] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [CrisisReports] (
    [Id] int NOT NULL IDENTITY,
    [Title] nvarchar(150) NOT NULL,
    [Description] nvarchar(2000) NOT NULL,
    [Location] nvarchar(200) NOT NULL,
    [CrisisType] nvarchar(max) NOT NULL,
    [Severity] nvarchar(max) NOT NULL,
    [Status] nvarchar(max) NOT NULL,
    [AffectedPeople] int NOT NULL,
    [ReportedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_CrisisReports] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [DonationAuditEvents] (
    [Id] int NOT NULL IDENTITY,
    [EntityType] nvarchar(24) NOT NULL,
    [EntityId] int NOT NULL,
    [Action] nvarchar(40) NOT NULL,
    [Note] nvarchar(500) NOT NULL,
    [ActorId] nvarchar(450) NOT NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_DonationAuditEvents] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [DonationCampaigns] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(150) NOT NULL,
    [Description] nvarchar(2000) NOT NULL,
    [Kind] nvarchar(15) NOT NULL,
    [TargetAmount] decimal(18,2) NOT NULL,
    [TargetUnit] nvarchar(30) NOT NULL,
    [StartsAt] datetimeoffset NOT NULL,
    [EndsAt] datetimeoffset NOT NULL,
    [Status] nvarchar(24) NOT NULL,
    [CreatedBy] nvarchar(450) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReviewedBy] nvarchar(450) NULL,
    [ReviewedAt] datetimeoffset NULL,
    [ReviewNote] nvarchar(500) NULL,
    CONSTRAINT [PK_DonationCampaigns] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DonationCampaigns_TargetAndDates] CHECK ([TargetAmount] > 0 AND [EndsAt] > [StartsAt])
);
GO


CREATE TABLE [Provinces] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(10) NOT NULL,
    [NameEnglish] nvarchar(100) NOT NULL,
    [NameSinhala] nvarchar(100) NULL,
    [NameTamil] nvarchar(100) NULL,
    CONSTRAINT [PK_Provinces] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ReliefOrganizations] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(150) NOT NULL,
    [District] nvarchar(150) NOT NULL,
    [PublicWebsite] nvarchar(300) NULL,
    CONSTRAINT [PK_ReliefOrganizations] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ResourceTypes] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(30) NOT NULL,
    [NameEnglish] nvarchar(150) NOT NULL,
    [NameSinhala] nvarchar(150) NOT NULL,
    [NameTamil] nvarchar(150) NOT NULL,
    [UnitOfMeasure] nvarchar(30) NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_ResourceTypes] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Shelters] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(150) NOT NULL,
    [District] nvarchar(150) NOT NULL,
    [Address] nvarchar(300) NOT NULL,
    [Accessibility] nvarchar(250) NOT NULL,
    [Capacity] int NOT NULL,
    [Occupied] int NOT NULL,
    [Latitude] float NULL,
    [Longitude] float NULL,
    CONSTRAINT [PK_Shelters] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Shelters_Coordinates] CHECK (([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)),
    CONSTRAINT [CK_Shelters_Occupancy] CHECK ([Capacity] > 0 AND [Occupied] >= 0 AND [Occupied] <= [Capacity])
);
GO


CREATE TABLE [AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserLogins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserRoles] (
    [UserId] nvarchar(450) NOT NULL,
    [RoleId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserTokens] (
    [UserId] nvarchar(450) NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [VolunteerProfiles] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Skills] nvarchar(250) NOT NULL,
    [District] nvarchar(150) NOT NULL,
    [LocationNotes] nvarchar(250) NULL,
    [AvailableFrom] datetimeoffset NULL,
    [AvailableUntil] datetimeoffset NULL,
    [Available] bit NOT NULL,
    [Verified] bit NOT NULL,
    [VerifiedBy] nvarchar(450) NULL,
    [VerifiedAt] datetimeoffset NULL,
    CONSTRAINT [PK_VolunteerProfiles] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VolunteerProfiles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Districts] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(10) NOT NULL,
    [NameEnglish] nvarchar(100) NOT NULL,
    [NameSinhala] nvarchar(100) NULL,
    [NameTamil] nvarchar(100) NULL,
    [ProvinceId] int NOT NULL,
    CONSTRAINT [PK_Districts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Districts_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [Provinces] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DSDivisions] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(20) NOT NULL,
    [NameEnglish] nvarchar(150) NOT NULL,
    [NameSinhala] nvarchar(150) NOT NULL,
    [NameTamil] nvarchar(150) NOT NULL,
    [DistrictId] int NOT NULL,
    [OfficialSourceUrl] nvarchar(500) NULL,
    [IsOfficiallyVerified] bit NOT NULL DEFAULT (0),
    [VerifiedBy] nvarchar(450) NULL,
    [VerifiedAt] datetimeoffset NULL,
    CONSTRAINT [PK_DSDivisions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DSDivisions_Districts_DistrictId] FOREIGN KEY ([DistrictId]) REFERENCES [Districts] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [GNDivisions] (
    [Id] int NOT NULL IDENTITY,
    [Code] nvarchar(20) NOT NULL,
    [NameEnglish] nvarchar(150) NOT NULL,
    [NameSinhala] nvarchar(150) NOT NULL,
    [NameTamil] nvarchar(150) NOT NULL,
    [DSDivisionId] int NOT NULL,
    [OfficialSourceUrl] nvarchar(500) NULL,
    [IsOfficiallyVerified] bit NOT NULL DEFAULT (0),
    [VerifiedBy] nvarchar(450) NULL,
    [VerifiedAt] datetimeoffset NULL,
    CONSTRAINT [PK_GNDivisions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GNDivisions_DSDivisions_DSDivisionId] FOREIGN KEY ([DSDivisionId]) REFERENCES [DSDivisions] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [EmergencyRequests] (
    [Id] int NOT NULL IDENTITY,
    [RequesterUserId] nvarchar(450) NULL,
    [Version] rowversion NOT NULL,
    [CrisisReportId] int NOT NULL,
    [RequestType] nvarchar(30) NOT NULL,
    [Description] nvarchar(2000) NOT NULL,
    [QuantityRequested] decimal(18,2) NOT NULL,
    [UnitOfMeasure] nvarchar(30) NOT NULL,
    [GNDivisionId] int NULL,
    [Priority] nvarchar(max) NOT NULL,
    [Status] nvarchar(max) NOT NULL,
    [RequestedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_EmergencyRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_EmergencyRequests_AspNetUsers_RequesterUserId] FOREIGN KEY ([RequesterUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EmergencyRequests_CrisisReports_CrisisReportId] FOREIGN KEY ([CrisisReportId]) REFERENCES [CrisisReports] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EmergencyRequests_GNDivisions_GNDivisionId] FOREIGN KEY ([GNDivisionId]) REFERENCES [GNDivisions] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [ResourceInventories] (
    [Id] int NOT NULL IDENTITY,
    [ResourceTypeId] int NOT NULL,
    [QuantityAvailable] decimal(18,2) NOT NULL,
    [StorageLocation] nvarchar(200) NOT NULL,
    [Latitude] float NULL,
    [Longitude] float NULL,
    [IsPublicLocation] bit NOT NULL DEFAULT (0),
    [GNDivisionId] int NULL,
    [LastUpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ResourceInventories] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_ResourceInventories_Coordinates] CHECK ((([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)) AND ([IsPublicLocation] = 0 OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL))),
    CONSTRAINT [FK_ResourceInventories_GNDivisions_GNDivisionId] FOREIGN KEY ([GNDivisionId]) REFERENCES [GNDivisions] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ResourceInventories_ResourceTypes_ResourceTypeId] FOREIGN KEY ([ResourceTypeId]) REFERENCES [ResourceTypes] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DonationExpenditures] (
    [Id] int NOT NULL IDENTITY,
    [CampaignId] int NULL,
    [EmergencyRequestId] int NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) NOT NULL,
    [Description] nvarchar(500) NOT NULL,
    [Status] nvarchar(24) NOT NULL,
    [RecordedBy] nvarchar(450) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [ReviewedBy] nvarchar(450) NULL,
    [ReviewedAt] datetimeoffset NULL,
    [ReviewNote] nvarchar(500) NULL,
    CONSTRAINT [PK_DonationExpenditures] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DonationExpenditures_Amount] CHECK ([Amount] > 0),
    CONSTRAINT [FK_DonationExpenditures_DonationCampaigns_CampaignId] FOREIGN KEY ([CampaignId]) REFERENCES [DonationCampaigns] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DonationExpenditures_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DonationRecords] (
    [Id] int NOT NULL IDENTITY,
    [ReliefOrganizationId] int NOT NULL,
    [DonorName] nvarchar(150) NOT NULL,
    [Campaign] nvarchar(150) NULL,
    [Kind] nvarchar(15) NOT NULL,
    [Description] nvarchar(200) NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Unit] nvarchar(30) NOT NULL,
    [RecordedBy] nvarchar(450) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [EmergencyRequestId] int NULL,
    [CampaignId] int NULL,
    [Status] nvarchar(24) NULL,
    [IsFlagged] bit NULL,
    [FlagReason] nvarchar(500) NULL,
    [ReviewedBy] nvarchar(450) NULL,
    [ReviewedAt] datetimeoffset NULL,
    [ReviewNote] nvarchar(500) NULL,
    [ReceivedBy] nvarchar(450) NULL,
    [ReceivedAt] datetimeoffset NULL,
    CONSTRAINT [PK_DonationRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DonationRecords_DonationCampaigns_CampaignId] FOREIGN KEY ([CampaignId]) REFERENCES [DonationCampaigns] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DonationRecords_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DonationRecords_ReliefOrganizations_ReliefOrganizationId] FOREIGN KEY ([ReliefOrganizationId]) REFERENCES [ReliefOrganizations] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ShelterPlacements] (
    [Id] int NOT NULL IDENTITY,
    [ShelterId] int NOT NULL,
    [EmergencyRequestId] int NOT NULL,
    [People] int NOT NULL,
    [ActorId] nvarchar(450) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReleasedAt] datetimeoffset NULL,
    [ReleasedBy] nvarchar(450) NULL,
    CONSTRAINT [PK_ShelterPlacements] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ShelterPlacements_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ShelterPlacements_Shelters_ShelterId] FOREIGN KEY ([ShelterId]) REFERENCES [Shelters] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [TriageRecommendations] (
    [Id] int NOT NULL IDENTITY,
    [EmergencyRequestId] int NOT NULL,
    [Priority] nvarchar(12) NOT NULL,
    [Score] int NOT NULL,
    [Confidence] nvarchar(40) NOT NULL,
    [ReasonsJson] nvarchar(max) NOT NULL,
    [Method] nvarchar(40) NOT NULL,
    [GeneratedBy] nvarchar(450) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [State] nvarchar(12) NOT NULL,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_TriageRecommendations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TriageRecommendations_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [VolunteerAssignments] (
    [Id] int NOT NULL IDENTITY,
    [VolunteerProfileId] int NOT NULL,
    [EmergencyRequestId] int NOT NULL,
    [Task] nvarchar(250) NOT NULL,
    [AssignedBy] nvarchar(450) NOT NULL,
    [AssignedAt] datetimeoffset NOT NULL,
    [Status] nvarchar(24) NULL,
    [ScheduledStart] datetimeoffset NULL,
    [ScheduledEnd] datetimeoffset NULL,
    [AcceptedAt] datetimeoffset NULL,
    [DeclinedAt] datetimeoffset NULL,
    [StartedAt] datetimeoffset NULL,
    [CompletedAt] datetimeoffset NULL,
    CONSTRAINT [PK_VolunteerAssignments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VolunteerAssignments_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_VolunteerAssignments_VolunteerProfiles_VolunteerProfileId] FOREIGN KEY ([VolunteerProfileId]) REFERENCES [VolunteerProfiles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ResourceAllocations] (
    [Id] int NOT NULL IDENTITY,
    [EmergencyRequestId] int NOT NULL,
    [ResourceInventoryId] int NOT NULL,
    [QuantityAllocated] decimal(18,2) NOT NULL,
    [Status] nvarchar(max) NOT NULL,
    [ApprovedBy] nvarchar(150) NULL,
    [ApprovedAt] datetime2 NULL,
    [ApprovalNotes] nvarchar(1000) NULL,
    [AllocatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ResourceAllocations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ResourceAllocations_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ResourceAllocations_ResourceInventories_ResourceInventoryId] FOREIGN KEY ([ResourceInventoryId]) REFERENCES [ResourceInventories] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DonationMovements] (
    [Id] int NOT NULL IDENTITY,
    [DonationRecordId] int NOT NULL,
    [Kind] nvarchar(15) NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [EmergencyRequestId] int NULL,
    [RecordedBy] nvarchar(450) NOT NULL,
    [RecordedAt] datetimeoffset NOT NULL,
    [Note] nvarchar(500) NOT NULL,
    CONSTRAINT [PK_DonationMovements] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_DonationMovements_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [FK_DonationMovements_DonationRecords_DonationRecordId] FOREIGN KEY ([DonationRecordId]) REFERENCES [DonationRecords] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_DonationMovements_EmergencyRequests_EmergencyRequestId] FOREIGN KEY ([EmergencyRequestId]) REFERENCES [EmergencyRequests] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [TriageReview] (
    [Id] int NOT NULL IDENTITY,
    [TriageRecommendationId] int NOT NULL,
    [Action] nvarchar(12) NOT NULL,
    [Priority] nvarchar(12) NULL,
    [Note] nvarchar(500) NOT NULL,
    [ActorId] nvarchar(450) NOT NULL,
    [ReviewedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_TriageReview] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TriageReview_TriageRecommendations_TriageRecommendationId] FOREIGN KEY ([TriageRecommendationId]) REFERENCES [TriageRecommendations] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [VolunteerAssignmentAudits] (
    [Id] int NOT NULL IDENTITY,
    [VolunteerAssignmentId] int NOT NULL,
    [Action] nvarchar(30) NOT NULL,
    [Note] nvarchar(500) NOT NULL,
    [ActorId] nvarchar(450) NOT NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_VolunteerAssignmentAudits] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_VolunteerAssignmentAudits_VolunteerAssignments_VolunteerAssignmentId] FOREIGN KEY ([VolunteerAssignmentId]) REFERENCES [VolunteerAssignments] ([Id]) ON DELETE CASCADE
);
GO


CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
GO


CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
GO


CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
GO


CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
GO


CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO


CREATE INDEX [IX_CaseNotifications_UserId_CreatedAt] ON [CaseNotifications] ([UserId], [CreatedAt]);
GO


CREATE UNIQUE INDEX [IX_Districts_ProvinceId_Code] ON [Districts] ([ProvinceId], [Code]);
GO


CREATE INDEX [IX_DonationAuditEvents_EntityType_EntityId_OccurredAt] ON [DonationAuditEvents] ([EntityType], [EntityId], [OccurredAt]);
GO


CREATE INDEX [IX_DonationCampaigns_Status_StartsAt_EndsAt] ON [DonationCampaigns] ([Status], [StartsAt], [EndsAt]);
GO


CREATE INDEX [IX_DonationExpenditures_CampaignId] ON [DonationExpenditures] ([CampaignId]);
GO


CREATE INDEX [IX_DonationExpenditures_EmergencyRequestId] ON [DonationExpenditures] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_DonationExpenditures_Status_RecordedAt] ON [DonationExpenditures] ([Status], [RecordedAt]);
GO


CREATE INDEX [IX_DonationMovements_DonationRecordId_Kind_RecordedAt] ON [DonationMovements] ([DonationRecordId], [Kind], [RecordedAt]);
GO


CREATE INDEX [IX_DonationMovements_EmergencyRequestId] ON [DonationMovements] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_DonationRecords_CampaignId_Status] ON [DonationRecords] ([CampaignId], [Status]);
GO


CREATE INDEX [IX_DonationRecords_EmergencyRequestId] ON [DonationRecords] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_DonationRecords_ReliefOrganizationId_RecordedAt] ON [DonationRecords] ([ReliefOrganizationId], [RecordedAt]);
GO


CREATE INDEX [IX_DonationRecords_Status_RecordedAt] ON [DonationRecords] ([Status], [RecordedAt]);
GO


CREATE UNIQUE INDEX [IX_DSDivisions_DistrictId_Code] ON [DSDivisions] ([DistrictId], [Code]);
GO


CREATE INDEX [IX_EmergencyRequests_CrisisReportId] ON [EmergencyRequests] ([CrisisReportId]);
GO


CREATE INDEX [IX_EmergencyRequests_GNDivisionId] ON [EmergencyRequests] ([GNDivisionId]);
GO


CREATE INDEX [IX_EmergencyRequests_RequesterUserId] ON [EmergencyRequests] ([RequesterUserId]);
GO


CREATE UNIQUE INDEX [IX_GNDivisions_DSDivisionId_Code] ON [GNDivisions] ([DSDivisionId], [Code]);
GO


CREATE UNIQUE INDEX [IX_Provinces_Code] ON [Provinces] ([Code]);
GO


CREATE INDEX [IX_ResourceAllocations_EmergencyRequestId] ON [ResourceAllocations] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_ResourceAllocations_ResourceInventoryId] ON [ResourceAllocations] ([ResourceInventoryId]);
GO


CREATE INDEX [IX_ResourceInventories_GNDivisionId] ON [ResourceInventories] ([GNDivisionId]);
GO


CREATE INDEX [IX_ResourceInventories_ResourceTypeId] ON [ResourceInventories] ([ResourceTypeId]);
GO


CREATE UNIQUE INDEX [IX_ResourceTypes_Code] ON [ResourceTypes] ([Code]);
GO


CREATE INDEX [IX_ShelterPlacements_EmergencyRequestId] ON [ShelterPlacements] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_ShelterPlacements_ShelterId] ON [ShelterPlacements] ([ShelterId]);
GO


CREATE UNIQUE INDEX [IX_TriageRecommendations_EmergencyRequestId] ON [TriageRecommendations] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_TriageReview_TriageRecommendationId] ON [TriageReview] ([TriageRecommendationId]);
GO


CREATE INDEX [IX_VolunteerAssignmentAudits_VolunteerAssignmentId] ON [VolunteerAssignmentAudits] ([VolunteerAssignmentId]);
GO


CREATE INDEX [IX_VolunteerAssignments_EmergencyRequestId] ON [VolunteerAssignments] ([EmergencyRequestId]);
GO


CREATE INDEX [IX_VolunteerAssignments_VolunteerProfileId_ScheduledStart_ScheduledEnd] ON [VolunteerAssignments] ([VolunteerProfileId], [ScheduledStart], [ScheduledEnd]);
GO


CREATE UNIQUE INDEX [IX_VolunteerProfiles_UserId] ON [VolunteerProfiles] ([UserId]);
GO
