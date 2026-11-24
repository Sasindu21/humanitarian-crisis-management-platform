using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdvancedVolunteerDonationManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VolunteerAssignments_VolunteerProfileId",
                table: "VolunteerAssignments");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AvailableFrom",
                table: "VolunteerProfiles",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AvailableUntil",
                table: "VolunteerProfiles",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocationNotes",
                table: "VolunteerProfiles",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptedAt",
                table: "VolunteerAssignments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeclinedAt",
                table: "VolunteerAssignments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledEnd",
                table: "VolunteerAssignments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledStart",
                table: "VolunteerAssignments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAt",
                table: "VolunteerAssignments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "VolunteerAssignments",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CampaignId",
                table: "DonationRecords",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FlagReason",
                table: "DonationRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFlagged",
                table: "DonationRecords",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReceivedAt",
                table: "DonationRecords",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceivedBy",
                table: "DonationRecords",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "DonationRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "DonationRecords",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                table: "DonationRecords",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "DonationRecords",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DonationAuditEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonationAuditEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DonationCampaigns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    TargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TargetUnit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonationCampaigns", x => x.Id);
                    table.CheckConstraint("CK_DonationCampaigns_TargetAndDates", "[TargetAmount] > 0 AND [EndsAt] > [StartsAt]");
                });

            migrationBuilder.CreateTable(
                name: "DonationMovements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DonationRecordId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EmergencyRequestId = table.Column<int>(type: "int", nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonationMovements", x => x.Id);
                    table.CheckConstraint("CK_DonationMovements_Quantity", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_DonationMovements_DonationRecords_DonationRecordId",
                        column: x => x.DonationRecordId,
                        principalTable: "DonationRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DonationMovements_EmergencyRequests_EmergencyRequestId",
                        column: x => x.EmergencyRequestId,
                        principalTable: "EmergencyRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VolunteerAssignmentAudits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VolunteerAssignmentId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VolunteerAssignmentAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VolunteerAssignmentAudits_VolunteerAssignments_VolunteerAssignmentId",
                        column: x => x.VolunteerAssignmentId,
                        principalTable: "VolunteerAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DonationExpenditures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampaignId = table.Column<int>(type: "int", nullable: true),
                    EmergencyRequestId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonationExpenditures", x => x.Id);
                    table.CheckConstraint("CK_DonationExpenditures_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_DonationExpenditures_DonationCampaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "DonationCampaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DonationExpenditures_EmergencyRequests_EmergencyRequestId",
                        column: x => x.EmergencyRequestId,
                        principalTable: "EmergencyRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerAssignments_VolunteerProfileId_ScheduledStart_ScheduledEnd",
                table: "VolunteerAssignments",
                columns: new[] { "VolunteerProfileId", "ScheduledStart", "ScheduledEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationRecords_CampaignId_Status",
                table: "DonationRecords",
                columns: new[] { "CampaignId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationRecords_Status_RecordedAt",
                table: "DonationRecords",
                columns: new[] { "Status", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationAuditEvents_EntityType_EntityId_OccurredAt",
                table: "DonationAuditEvents",
                columns: new[] { "EntityType", "EntityId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationCampaigns_Status_StartsAt_EndsAt",
                table: "DonationCampaigns",
                columns: new[] { "Status", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationExpenditures_CampaignId",
                table: "DonationExpenditures",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_DonationExpenditures_EmergencyRequestId",
                table: "DonationExpenditures",
                column: "EmergencyRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_DonationExpenditures_Status_RecordedAt",
                table: "DonationExpenditures",
                columns: new[] { "Status", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationMovements_DonationRecordId_Kind_RecordedAt",
                table: "DonationMovements",
                columns: new[] { "DonationRecordId", "Kind", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DonationMovements_EmergencyRequestId",
                table: "DonationMovements",
                column: "EmergencyRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerAssignmentAudits_VolunteerAssignmentId",
                table: "VolunteerAssignmentAudits",
                column: "VolunteerAssignmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_DonationRecords_DonationCampaigns_CampaignId",
                table: "DonationRecords",
                column: "CampaignId",
                principalTable: "DonationCampaigns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DonationRecords_DonationCampaigns_CampaignId",
                table: "DonationRecords");

            migrationBuilder.DropTable(
                name: "DonationAuditEvents");

            migrationBuilder.DropTable(
                name: "DonationExpenditures");

            migrationBuilder.DropTable(
                name: "DonationMovements");

            migrationBuilder.DropTable(
                name: "VolunteerAssignmentAudits");

            migrationBuilder.DropTable(
                name: "DonationCampaigns");

            migrationBuilder.DropIndex(
                name: "IX_VolunteerAssignments_VolunteerProfileId_ScheduledStart_ScheduledEnd",
                table: "VolunteerAssignments");

            migrationBuilder.DropIndex(
                name: "IX_DonationRecords_CampaignId_Status",
                table: "DonationRecords");

            migrationBuilder.DropIndex(
                name: "IX_DonationRecords_Status_RecordedAt",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "AvailableFrom",
                table: "VolunteerProfiles");

            migrationBuilder.DropColumn(
                name: "AvailableUntil",
                table: "VolunteerProfiles");

            migrationBuilder.DropColumn(
                name: "LocationNotes",
                table: "VolunteerProfiles");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "DeclinedAt",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "ScheduledEnd",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "ScheduledStart",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "VolunteerAssignments");

            migrationBuilder.DropColumn(
                name: "CampaignId",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "FlagReason",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "IsFlagged",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "ReceivedBy",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "DonationRecords");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "DonationRecords");

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerAssignments_VolunteerProfileId",
                table: "VolunteerAssignments",
                column: "VolunteerProfileId");
        }
    }
}
