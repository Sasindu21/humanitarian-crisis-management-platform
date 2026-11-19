using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261118060332_AddCoordinatedOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RequesterUserId",
            table: "EmergencyRequests",
            type: "nvarchar(450)",
            maxLength: 450,
            nullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "Version",
            table: "EmergencyRequests",
            type: "rowversion",
            rowVersion: true,
            nullable: false,
            defaultValue: new byte[0]);

        migrationBuilder.CreateTable(
            name: "CaseNotifications",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                Message = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CaseNotifications", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ReliefOrganizations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                District = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                PublicWebsite = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReliefOrganizations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Shelters",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                District = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Accessibility = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                Capacity = table.Column<int>(type: "int", nullable: false),
                Occupied = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shelters", x => x.Id);
                table.CheckConstraint("CK_Shelters_Occupancy", "[Capacity] > 0 AND [Occupied] >= 0 AND [Occupied] <= [Capacity]");
            });

        migrationBuilder.CreateTable(
            name: "TriageRecommendations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                Priority = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                Score = table.Column<int>(type: "int", nullable: false),
                Confidence = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                ReasonsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Method = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                GeneratedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                State = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TriageRecommendations", x => x.Id);
                table.ForeignKey(
                    name: "FK_TriageRecommendations_EmergencyRequests_EmergencyRequestId",
                    column: x => x.EmergencyRequestId,
                    principalTable: "EmergencyRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VolunteerProfiles",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                Skills = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                District = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Available = table.Column<bool>(type: "bit", nullable: false),
                Verified = table.Column<bool>(type: "bit", nullable: false),
                VerifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VolunteerProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_VolunteerProfiles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DonationRecords",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ReliefOrganizationId = table.Column<int>(type: "int", nullable: false),
                DonorName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Campaign = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                Kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DonationRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_DonationRecords_EmergencyRequests_EmergencyRequestId",
                    column: x => x.EmergencyRequestId,
                    principalTable: "EmergencyRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DonationRecords_ReliefOrganizations_ReliefOrganizationId",
                    column: x => x.ReliefOrganizationId,
                    principalTable: "ReliefOrganizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ShelterPlacements",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ShelterId = table.Column<int>(type: "int", nullable: false),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                People = table.Column<int>(type: "int", nullable: false),
                ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReleasedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ReleasedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ShelterPlacements", x => x.Id);
                table.ForeignKey(
                    name: "FK_ShelterPlacements_EmergencyRequests_EmergencyRequestId",
                    column: x => x.EmergencyRequestId,
                    principalTable: "EmergencyRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ShelterPlacements_Shelters_ShelterId",
                    column: x => x.ShelterId,
                    principalTable: "Shelters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TriageReview",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TriageRecommendationId = table.Column<int>(type: "int", nullable: false),
                Action = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                Priority = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TriageReview", x => x.Id);
                table.ForeignKey(
                    name: "FK_TriageReview_TriageRecommendations_TriageRecommendationId",
                    column: x => x.TriageRecommendationId,
                    principalTable: "TriageRecommendations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "VolunteerAssignments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                VolunteerProfileId = table.Column<int>(type: "int", nullable: false),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                Task = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                AssignedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VolunteerAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_VolunteerAssignments_EmergencyRequests_EmergencyRequestId",
                    column: x => x.EmergencyRequestId,
                    principalTable: "EmergencyRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VolunteerAssignments_VolunteerProfiles_VolunteerProfileId",
                    column: x => x.VolunteerProfileId,
                    principalTable: "VolunteerProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EmergencyRequests_RequesterUserId",
            table: "EmergencyRequests",
            column: "RequesterUserId");

        migrationBuilder.CreateIndex(
            name: "IX_CaseNotifications_UserId_CreatedAt",
            table: "CaseNotifications",
            columns: new[] { "UserId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_DonationRecords_EmergencyRequestId",
            table: "DonationRecords",
            column: "EmergencyRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_DonationRecords_ReliefOrganizationId_RecordedAt",
            table: "DonationRecords",
            columns: new[] { "ReliefOrganizationId", "RecordedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ShelterPlacements_EmergencyRequestId",
            table: "ShelterPlacements",
            column: "EmergencyRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ShelterPlacements_ShelterId",
            table: "ShelterPlacements",
            column: "ShelterId");

        migrationBuilder.CreateIndex(
            name: "IX_TriageRecommendations_EmergencyRequestId",
            table: "TriageRecommendations",
            column: "EmergencyRequestId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TriageReview_TriageRecommendationId",
            table: "TriageReview",
            column: "TriageRecommendationId");

        migrationBuilder.CreateIndex(
            name: "IX_VolunteerAssignments_EmergencyRequestId",
            table: "VolunteerAssignments",
            column: "EmergencyRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_VolunteerAssignments_VolunteerProfileId",
            table: "VolunteerAssignments",
            column: "VolunteerProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_VolunteerProfiles_UserId",
            table: "VolunteerProfiles",
            column: "UserId",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_EmergencyRequests_AspNetUsers_RequesterUserId",
            table: "EmergencyRequests",
            column: "RequesterUserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_EmergencyRequests_AspNetUsers_RequesterUserId",
            table: "EmergencyRequests");

        migrationBuilder.DropTable(
            name: "CaseNotifications");

        migrationBuilder.DropTable(
            name: "DonationRecords");

        migrationBuilder.DropTable(
            name: "ShelterPlacements");

        migrationBuilder.DropTable(
            name: "TriageReview");

        migrationBuilder.DropTable(
            name: "VolunteerAssignments");

        migrationBuilder.DropTable(
            name: "ReliefOrganizations");

        migrationBuilder.DropTable(
            name: "Shelters");

        migrationBuilder.DropTable(
            name: "TriageRecommendations");

        migrationBuilder.DropTable(
            name: "VolunteerProfiles");

        migrationBuilder.DropIndex(
            name: "IX_EmergencyRequests_RequesterUserId",
            table: "EmergencyRequests");

        migrationBuilder.DropColumn(
            name: "RequesterUserId",
            table: "EmergencyRequests");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "EmergencyRequests");
    }
}
