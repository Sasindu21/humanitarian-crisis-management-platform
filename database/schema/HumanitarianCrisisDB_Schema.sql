-- HUMANAID Database Schema Reference
-- Use EF Core migrations for database setup.
-- Do not execute this file alongside migrations.
/****** Object:  Table [dbo].[__EFMigrationsHistory]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[__EFMigrationsHistory](
	[MigrationId] [nvarchar](150) NOT NULL,
	[ProductVersion] [nvarchar](32) NOT NULL,
 CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY CLUSTERED 
(
	[MigrationId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetRoleClaims]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetRoleClaims](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[RoleId] [nvarchar](450) NOT NULL,
	[ClaimType] [nvarchar](max) NULL,
	[ClaimValue] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetRoles]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetRoles](
	[Id] [nvarchar](450) NOT NULL,
	[Name] [nvarchar](256) NULL,
	[NormalizedName] [nvarchar](256) NULL,
	[ConcurrencyStamp] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetRoles] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetUserClaims]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetUserClaims](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[UserId] [nvarchar](450) NOT NULL,
	[ClaimType] [nvarchar](max) NULL,
	[ClaimValue] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetUserLogins]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetUserLogins](
	[LoginProvider] [nvarchar](450) NOT NULL,
	[ProviderKey] [nvarchar](450) NOT NULL,
	[ProviderDisplayName] [nvarchar](max) NULL,
	[UserId] [nvarchar](450) NOT NULL,
 CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY CLUSTERED 
(
	[LoginProvider] ASC,
	[ProviderKey] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetUserRoles]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetUserRoles](
	[UserId] [nvarchar](450) NOT NULL,
	[RoleId] [nvarchar](450) NOT NULL,
 CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY CLUSTERED 
(
	[UserId] ASC,
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetUsers]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetUsers](
	[Id] [nvarchar](450) NOT NULL,
	[FullName] [nvarchar](150) NOT NULL,
	[CreatedAt] [datetime2](7) NOT NULL,
	[UserName] [nvarchar](256) NULL,
	[NormalizedUserName] [nvarchar](256) NULL,
	[Email] [nvarchar](256) NULL,
	[NormalizedEmail] [nvarchar](256) NULL,
	[EmailConfirmed] [bit] NOT NULL,
	[PasswordHash] [nvarchar](max) NULL,
	[SecurityStamp] [nvarchar](max) NULL,
	[ConcurrencyStamp] [nvarchar](max) NULL,
	[PhoneNumber] [nvarchar](max) NULL,
	[PhoneNumberConfirmed] [bit] NOT NULL,
	[TwoFactorEnabled] [bit] NOT NULL,
	[LockoutEnd] [datetimeoffset](7) NULL,
	[LockoutEnabled] [bit] NOT NULL,
	[AccessFailedCount] [int] NOT NULL,
 CONSTRAINT [PK_AspNetUsers] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AspNetUserTokens]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AspNetUserTokens](
	[UserId] [nvarchar](450) NOT NULL,
	[LoginProvider] [nvarchar](450) NOT NULL,
	[Name] [nvarchar](450) NOT NULL,
	[Value] [nvarchar](max) NULL,
 CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY CLUSTERED 
(
	[UserId] ASC,
	[LoginProvider] ASC,
	[Name] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[CaseNotifications]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[CaseNotifications](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[UserId] [nvarchar](450) NOT NULL,
	[EmergencyRequestId] [int] NOT NULL,
	[Message] [nvarchar](220) NOT NULL,
	[CreatedAt] [datetimeoffset](7) NOT NULL,
	[ReadAt] [datetimeoffset](7) NULL,
 CONSTRAINT [PK_CaseNotifications] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[CrisisReports]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[CrisisReports](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Title] [nvarchar](150) NOT NULL,
	[Description] [nvarchar](2000) NOT NULL,
	[Location] [nvarchar](200) NOT NULL,
	[CrisisType] [nvarchar](max) NOT NULL,
	[Severity] [nvarchar](max) NOT NULL,
	[Status] [nvarchar](max) NOT NULL,
	[AffectedPeople] [int] NOT NULL,
	[ReportedAt] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_CrisisReports] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[Districts]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[Districts](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Code] [nvarchar](10) NOT NULL,
	[NameEnglish] [nvarchar](100) NOT NULL,
	[NameSinhala] [nvarchar](100) NOT NULL,
	[NameTamil] [nvarchar](100) NOT NULL,
	[ProvinceId] [int] NOT NULL,
 CONSTRAINT [PK_Districts] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[DonationRecords]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[DonationRecords](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[ReliefOrganizationId] [int] NOT NULL,
	[DonorName] [nvarchar](150) NOT NULL,
	[Campaign] [nvarchar](150) NULL,
	[Kind] [nvarchar](15) NOT NULL,
	[Description] [nvarchar](200) NOT NULL,
	[Quantity] [decimal](18, 2) NOT NULL,
	[Unit] [nvarchar](30) NOT NULL,
	[RecordedBy] [nvarchar](450) NOT NULL,
	[RecordedAt] [datetimeoffset](7) NOT NULL,
	[EmergencyRequestId] [int] NULL,
 CONSTRAINT [PK_DonationRecords] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[DSDivisions]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[DSDivisions](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Code] [nvarchar](20) NOT NULL,
	[NameEnglish] [nvarchar](150) NOT NULL,
	[NameSinhala] [nvarchar](150) NOT NULL,
	[NameTamil] [nvarchar](150) NOT NULL,
	[DistrictId] [int] NOT NULL,
 CONSTRAINT [PK_DSDivisions] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[EmergencyRequests]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[EmergencyRequests](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[CrisisReportId] [int] NOT NULL,
	[RequestType] [nvarchar](30) NOT NULL,
	[Description] [nvarchar](2000) NOT NULL,
	[QuantityRequested] [decimal](18, 2) NOT NULL,
	[UnitOfMeasure] [nvarchar](30) NOT NULL,
	[GNDivisionId] [int] NULL,
	[Priority] [nvarchar](max) NOT NULL,
	[Status] [nvarchar](max) NOT NULL,
	[RequestedAt] [datetime2](7) NOT NULL,
	[RequesterUserId] [nvarchar](450) NULL,
	[Version] [timestamp] NOT NULL,
 CONSTRAINT [PK_EmergencyRequests] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[GNDivisions]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[GNDivisions](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Code] [nvarchar](20) NOT NULL,
	[NameEnglish] [nvarchar](150) NOT NULL,
	[NameSinhala] [nvarchar](150) NOT NULL,
	[NameTamil] [nvarchar](150) NOT NULL,
	[DSDivisionId] [int] NOT NULL,
 CONSTRAINT [PK_GNDivisions] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[Provinces]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[Provinces](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Code] [nvarchar](10) NOT NULL,
	[NameEnglish] [nvarchar](100) NOT NULL,
	[NameSinhala] [nvarchar](100) NOT NULL,
	[NameTamil] [nvarchar](100) NOT NULL,
 CONSTRAINT [PK_Provinces] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ReliefOrganizations]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ReliefOrganizations](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Name] [nvarchar](150) NOT NULL,
	[District] [nvarchar](150) NOT NULL,
	[PublicWebsite] [nvarchar](300) NULL,
 CONSTRAINT [PK_ReliefOrganizations] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ResourceAllocations]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ResourceAllocations](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[EmergencyRequestId] [int] NOT NULL,
	[ResourceInventoryId] [int] NOT NULL,
	[QuantityAllocated] [decimal](18, 2) NOT NULL,
	[Status] [nvarchar](max) NOT NULL,
	[ApprovedBy] [nvarchar](150) NULL,
	[ApprovedAt] [datetime2](7) NULL,
	[ApprovalNotes] [nvarchar](1000) NULL,
	[AllocatedAt] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_ResourceAllocations] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ResourceInventories]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ResourceInventories](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[ResourceTypeId] [int] NOT NULL,
	[QuantityAvailable] [decimal](18, 2) NOT NULL,
	[StorageLocation] [nvarchar](200) NOT NULL,
	[GNDivisionId] [int] NULL,
	[LastUpdatedAt] [datetime2](7) NOT NULL,
 CONSTRAINT [PK_ResourceInventories] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ResourceTypes]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ResourceTypes](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Code] [nvarchar](30) NOT NULL,
	[NameEnglish] [nvarchar](150) NOT NULL,
	[NameSinhala] [nvarchar](150) NOT NULL,
	[NameTamil] [nvarchar](150) NOT NULL,
	[UnitOfMeasure] [nvarchar](30) NOT NULL,
	[IsActive] [bit] NOT NULL,
 CONSTRAINT [PK_ResourceTypes] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ShelterPlacements]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ShelterPlacements](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[ShelterId] [int] NOT NULL,
	[EmergencyRequestId] [int] NOT NULL,
	[People] [int] NOT NULL,
	[ActorId] [nvarchar](450) NOT NULL,
	[CreatedAt] [datetimeoffset](7) NOT NULL,
	[ReleasedAt] [datetimeoffset](7) NULL,
	[ReleasedBy] [nvarchar](450) NULL,
 CONSTRAINT [PK_ShelterPlacements] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[Shelters]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[Shelters](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[Name] [nvarchar](150) NOT NULL,
	[District] [nvarchar](150) NOT NULL,
	[Address] [nvarchar](300) NOT NULL,
	[Accessibility] [nvarchar](250) NOT NULL,
	[Capacity] [int] NOT NULL,
	[Occupied] [int] NOT NULL,
 CONSTRAINT [PK_Shelters] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[TriageRecommendations]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TriageRecommendations](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[EmergencyRequestId] [int] NOT NULL,
	[Priority] [nvarchar](12) NOT NULL,
	[Score] [int] NOT NULL,
	[Confidence] [nvarchar](40) NOT NULL,
	[ReasonsJson] [nvarchar](max) NOT NULL,
	[Method] [nvarchar](40) NOT NULL,
	[GeneratedBy] [nvarchar](450) NOT NULL,
	[CreatedAt] [datetimeoffset](7) NOT NULL,
	[State] [nvarchar](12) NOT NULL,
	[Version] [timestamp] NOT NULL,
 CONSTRAINT [PK_TriageRecommendations] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[TriageReview]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TriageReview](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[TriageRecommendationId] [int] NOT NULL,
	[Action] [nvarchar](12) NOT NULL,
	[Priority] [nvarchar](12) NULL,
	[Note] [nvarchar](500) NOT NULL,
	[ActorId] [nvarchar](450) NOT NULL,
	[ReviewedAt] [datetimeoffset](7) NOT NULL,
 CONSTRAINT [PK_TriageReview] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[VolunteerAssignments]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[VolunteerAssignments](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[VolunteerProfileId] [int] NOT NULL,
	[EmergencyRequestId] [int] NOT NULL,
	[Task] [nvarchar](250) NOT NULL,
	[AssignedBy] [nvarchar](450) NOT NULL,
	[AssignedAt] [datetimeoffset](7) NOT NULL,
	[CompletedAt] [datetimeoffset](7) NULL,
 CONSTRAINT [PK_VolunteerAssignments] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[VolunteerProfiles]    Script Date: 2026-11-23 10:44:08 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[VolunteerProfiles](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[UserId] [nvarchar](450) NOT NULL,
	[Skills] [nvarchar](250) NOT NULL,
	[District] [nvarchar](150) NOT NULL,
	[Available] [bit] NOT NULL,
	[Verified] [bit] NOT NULL,
	[VerifiedBy] [nvarchar](450) NULL,
	[VerifiedAt] [datetimeoffset](7) NULL,
 CONSTRAINT [PK_VolunteerProfiles] PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_AspNetRoleClaims_RoleId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_AspNetRoleClaims_RoleId] ON [dbo].[AspNetRoleClaims]
(
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [RoleNameIndex]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [RoleNameIndex] ON [dbo].[AspNetRoles]
(
	[NormalizedName] ASC
)
WHERE ([NormalizedName] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_AspNetUserClaims_UserId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_AspNetUserClaims_UserId] ON [dbo].[AspNetUserClaims]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_AspNetUserLogins_UserId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_AspNetUserLogins_UserId] ON [dbo].[AspNetUserLogins]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_AspNetUserRoles_RoleId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_AspNetUserRoles_RoleId] ON [dbo].[AspNetUserRoles]
(
	[RoleId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [EmailIndex]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [EmailIndex] ON [dbo].[AspNetUsers]
(
	[NormalizedEmail] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [UserNameIndex]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [UserNameIndex] ON [dbo].[AspNetUsers]
(
	[NormalizedUserName] ASC
)
WHERE ([NormalizedUserName] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_CaseNotifications_UserId_CreatedAt]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_CaseNotifications_UserId_CreatedAt] ON [dbo].[CaseNotifications]
(
	[UserId] ASC,
	[CreatedAt] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_Districts_ProvinceId_Code]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_Districts_ProvinceId_Code] ON [dbo].[Districts]
(
	[ProvinceId] ASC,
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_DonationRecords_EmergencyRequestId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_DonationRecords_EmergencyRequestId] ON [dbo].[DonationRecords]
(
	[EmergencyRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_DonationRecords_ReliefOrganizationId_RecordedAt]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_DonationRecords_ReliefOrganizationId_RecordedAt] ON [dbo].[DonationRecords]
(
	[ReliefOrganizationId] ASC,
	[RecordedAt] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_DSDivisions_DistrictId_Code]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_DSDivisions_DistrictId_Code] ON [dbo].[DSDivisions]
(
	[DistrictId] ASC,
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_EmergencyRequests_CrisisReportId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_EmergencyRequests_CrisisReportId] ON [dbo].[EmergencyRequests]
(
	[CrisisReportId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_EmergencyRequests_GNDivisionId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_EmergencyRequests_GNDivisionId] ON [dbo].[EmergencyRequests]
(
	[GNDivisionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_EmergencyRequests_RequesterUserId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_EmergencyRequests_RequesterUserId] ON [dbo].[EmergencyRequests]
(
	[RequesterUserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_GNDivisions_DSDivisionId_Code]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_GNDivisions_DSDivisionId_Code] ON [dbo].[GNDivisions]
(
	[DSDivisionId] ASC,
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_Provinces_Code]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_Provinces_Code] ON [dbo].[Provinces]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ResourceAllocations_EmergencyRequestId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ResourceAllocations_EmergencyRequestId] ON [dbo].[ResourceAllocations]
(
	[EmergencyRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ResourceAllocations_ResourceInventoryId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ResourceAllocations_ResourceInventoryId] ON [dbo].[ResourceAllocations]
(
	[ResourceInventoryId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ResourceInventories_GNDivisionId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ResourceInventories_GNDivisionId] ON [dbo].[ResourceInventories]
(
	[GNDivisionId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ResourceInventories_ResourceTypeId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ResourceInventories_ResourceTypeId] ON [dbo].[ResourceInventories]
(
	[ResourceTypeId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_ResourceTypes_Code]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_ResourceTypes_Code] ON [dbo].[ResourceTypes]
(
	[Code] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ShelterPlacements_EmergencyRequestId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ShelterPlacements_EmergencyRequestId] ON [dbo].[ShelterPlacements]
(
	[EmergencyRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ShelterPlacements_ShelterId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_ShelterPlacements_ShelterId] ON [dbo].[ShelterPlacements]
(
	[ShelterId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_TriageRecommendations_EmergencyRequestId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_TriageRecommendations_EmergencyRequestId] ON [dbo].[TriageRecommendations]
(
	[EmergencyRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_TriageReview_TriageRecommendationId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_TriageReview_TriageRecommendationId] ON [dbo].[TriageReview]
(
	[TriageRecommendationId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_VolunteerAssignments_EmergencyRequestId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_VolunteerAssignments_EmergencyRequestId] ON [dbo].[VolunteerAssignments]
(
	[EmergencyRequestId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_VolunteerAssignments_VolunteerProfileId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE NONCLUSTERED INDEX [IX_VolunteerAssignments_VolunteerProfileId] ON [dbo].[VolunteerAssignments]
(
	[VolunteerProfileId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_VolunteerProfiles_UserId]    Script Date: 2026-11-23 10:44:08 PM ******/
CREATE UNIQUE NONCLUSTERED INDEX [IX_VolunteerProfiles_UserId] ON [dbo].[VolunteerProfiles]
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
ALTER TABLE [dbo].[AspNetRoleClaims]  WITH CHECK ADD  CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY([RoleId])
REFERENCES [dbo].[AspNetRoles] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetRoleClaims] CHECK CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId]
GO
ALTER TABLE [dbo].[AspNetUserClaims]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetUserClaims] CHECK CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId]
GO
ALTER TABLE [dbo].[AspNetUserLogins]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetUserLogins] CHECK CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId]
GO
ALTER TABLE [dbo].[AspNetUserRoles]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY([RoleId])
REFERENCES [dbo].[AspNetRoles] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetUserRoles] CHECK CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId]
GO
ALTER TABLE [dbo].[AspNetUserRoles]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetUserRoles] CHECK CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId]
GO
ALTER TABLE [dbo].[AspNetUserTokens]  WITH CHECK ADD  CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[AspNetUserTokens] CHECK CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId]
GO
ALTER TABLE [dbo].[Districts]  WITH CHECK ADD  CONSTRAINT [FK_Districts_Provinces_ProvinceId] FOREIGN KEY([ProvinceId])
REFERENCES [dbo].[Provinces] ([Id])
GO
ALTER TABLE [dbo].[Districts] CHECK CONSTRAINT [FK_Districts_Provinces_ProvinceId]
GO
ALTER TABLE [dbo].[DonationRecords]  WITH CHECK ADD  CONSTRAINT [FK_DonationRecords_EmergencyRequests_EmergencyRequestId] FOREIGN KEY([EmergencyRequestId])
REFERENCES [dbo].[EmergencyRequests] ([Id])
GO
ALTER TABLE [dbo].[DonationRecords] CHECK CONSTRAINT [FK_DonationRecords_EmergencyRequests_EmergencyRequestId]
GO
ALTER TABLE [dbo].[DonationRecords]  WITH CHECK ADD  CONSTRAINT [FK_DonationRecords_ReliefOrganizations_ReliefOrganizationId] FOREIGN KEY([ReliefOrganizationId])
REFERENCES [dbo].[ReliefOrganizations] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[DonationRecords] CHECK CONSTRAINT [FK_DonationRecords_ReliefOrganizations_ReliefOrganizationId]
GO
ALTER TABLE [dbo].[DSDivisions]  WITH CHECK ADD  CONSTRAINT [FK_DSDivisions_Districts_DistrictId] FOREIGN KEY([DistrictId])
REFERENCES [dbo].[Districts] ([Id])
GO
ALTER TABLE [dbo].[DSDivisions] CHECK CONSTRAINT [FK_DSDivisions_Districts_DistrictId]
GO
ALTER TABLE [dbo].[EmergencyRequests]  WITH CHECK ADD  CONSTRAINT [FK_EmergencyRequests_AspNetUsers_RequesterUserId] FOREIGN KEY([RequesterUserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
GO
ALTER TABLE [dbo].[EmergencyRequests] CHECK CONSTRAINT [FK_EmergencyRequests_AspNetUsers_RequesterUserId]
GO
ALTER TABLE [dbo].[EmergencyRequests]  WITH CHECK ADD  CONSTRAINT [FK_EmergencyRequests_CrisisReports_CrisisReportId] FOREIGN KEY([CrisisReportId])
REFERENCES [dbo].[CrisisReports] ([Id])
GO
ALTER TABLE [dbo].[EmergencyRequests] CHECK CONSTRAINT [FK_EmergencyRequests_CrisisReports_CrisisReportId]
GO
ALTER TABLE [dbo].[EmergencyRequests]  WITH CHECK ADD  CONSTRAINT [FK_EmergencyRequests_GNDivisions_GNDivisionId] FOREIGN KEY([GNDivisionId])
REFERENCES [dbo].[GNDivisions] ([Id])
GO
ALTER TABLE [dbo].[EmergencyRequests] CHECK CONSTRAINT [FK_EmergencyRequests_GNDivisions_GNDivisionId]
GO
ALTER TABLE [dbo].[GNDivisions]  WITH CHECK ADD  CONSTRAINT [FK_GNDivisions_DSDivisions_DSDivisionId] FOREIGN KEY([DSDivisionId])
REFERENCES [dbo].[DSDivisions] ([Id])
GO
ALTER TABLE [dbo].[GNDivisions] CHECK CONSTRAINT [FK_GNDivisions_DSDivisions_DSDivisionId]
GO
ALTER TABLE [dbo].[ResourceAllocations]  WITH CHECK ADD  CONSTRAINT [FK_ResourceAllocations_EmergencyRequests_EmergencyRequestId] FOREIGN KEY([EmergencyRequestId])
REFERENCES [dbo].[EmergencyRequests] ([Id])
GO
ALTER TABLE [dbo].[ResourceAllocations] CHECK CONSTRAINT [FK_ResourceAllocations_EmergencyRequests_EmergencyRequestId]
GO
ALTER TABLE [dbo].[ResourceAllocations]  WITH CHECK ADD  CONSTRAINT [FK_ResourceAllocations_ResourceInventories_ResourceInventoryId] FOREIGN KEY([ResourceInventoryId])
REFERENCES [dbo].[ResourceInventories] ([Id])
GO
ALTER TABLE [dbo].[ResourceAllocations] CHECK CONSTRAINT [FK_ResourceAllocations_ResourceInventories_ResourceInventoryId]
GO
ALTER TABLE [dbo].[ResourceInventories]  WITH CHECK ADD  CONSTRAINT [FK_ResourceInventories_GNDivisions_GNDivisionId] FOREIGN KEY([GNDivisionId])
REFERENCES [dbo].[GNDivisions] ([Id])
GO
ALTER TABLE [dbo].[ResourceInventories] CHECK CONSTRAINT [FK_ResourceInventories_GNDivisions_GNDivisionId]
GO
ALTER TABLE [dbo].[ResourceInventories]  WITH CHECK ADD  CONSTRAINT [FK_ResourceInventories_ResourceTypes_ResourceTypeId] FOREIGN KEY([ResourceTypeId])
REFERENCES [dbo].[ResourceTypes] ([Id])
GO
ALTER TABLE [dbo].[ResourceInventories] CHECK CONSTRAINT [FK_ResourceInventories_ResourceTypes_ResourceTypeId]
GO
ALTER TABLE [dbo].[ShelterPlacements]  WITH CHECK ADD  CONSTRAINT [FK_ShelterPlacements_EmergencyRequests_EmergencyRequestId] FOREIGN KEY([EmergencyRequestId])
REFERENCES [dbo].[EmergencyRequests] ([Id])
GO
ALTER TABLE [dbo].[ShelterPlacements] CHECK CONSTRAINT [FK_ShelterPlacements_EmergencyRequests_EmergencyRequestId]
GO
ALTER TABLE [dbo].[ShelterPlacements]  WITH CHECK ADD  CONSTRAINT [FK_ShelterPlacements_Shelters_ShelterId] FOREIGN KEY([ShelterId])
REFERENCES [dbo].[Shelters] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[ShelterPlacements] CHECK CONSTRAINT [FK_ShelterPlacements_Shelters_ShelterId]
GO
ALTER TABLE [dbo].[TriageRecommendations]  WITH CHECK ADD  CONSTRAINT [FK_TriageRecommendations_EmergencyRequests_EmergencyRequestId] FOREIGN KEY([EmergencyRequestId])
REFERENCES [dbo].[EmergencyRequests] ([Id])
GO
ALTER TABLE [dbo].[TriageRecommendations] CHECK CONSTRAINT [FK_TriageRecommendations_EmergencyRequests_EmergencyRequestId]
GO
ALTER TABLE [dbo].[TriageReview]  WITH CHECK ADD  CONSTRAINT [FK_TriageReview_TriageRecommendations_TriageRecommendationId] FOREIGN KEY([TriageRecommendationId])
REFERENCES [dbo].[TriageRecommendations] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[TriageReview] CHECK CONSTRAINT [FK_TriageReview_TriageRecommendations_TriageRecommendationId]
GO
ALTER TABLE [dbo].[VolunteerAssignments]  WITH CHECK ADD  CONSTRAINT [FK_VolunteerAssignments_EmergencyRequests_EmergencyRequestId] FOREIGN KEY([EmergencyRequestId])
REFERENCES [dbo].[EmergencyRequests] ([Id])
GO
ALTER TABLE [dbo].[VolunteerAssignments] CHECK CONSTRAINT [FK_VolunteerAssignments_EmergencyRequests_EmergencyRequestId]
GO
ALTER TABLE [dbo].[VolunteerAssignments]  WITH CHECK ADD  CONSTRAINT [FK_VolunteerAssignments_VolunteerProfiles_VolunteerProfileId] FOREIGN KEY([VolunteerProfileId])
REFERENCES [dbo].[VolunteerProfiles] ([Id])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[VolunteerAssignments] CHECK CONSTRAINT [FK_VolunteerAssignments_VolunteerProfiles_VolunteerProfileId]
GO
ALTER TABLE [dbo].[VolunteerProfiles]  WITH CHECK ADD  CONSTRAINT [FK_VolunteerProfiles_AspNetUsers_UserId] FOREIGN KEY([UserId])
REFERENCES [dbo].[AspNetUsers] ([Id])
GO
ALTER TABLE [dbo].[VolunteerProfiles] CHECK CONSTRAINT [FK_VolunteerProfiles_AspNetUsers_UserId]
GO
ALTER TABLE [dbo].[Shelters]  WITH CHECK ADD  CONSTRAINT [CK_Shelters_Occupancy] CHECK  (([Capacity]>(0) AND [Occupied]>=(0) AND [Occupied]<=[Capacity]))
GO
ALTER TABLE [dbo].[Shelters] CHECK CONSTRAINT [CK_Shelters_Occupancy]
GO

