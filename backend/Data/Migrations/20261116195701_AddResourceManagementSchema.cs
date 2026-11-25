using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261116195701_AddResourceManagementSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EmergencyRequests",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CrisisReportId = table.Column<int>(type: "int", nullable: false),
                RequestType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                QuantityRequested = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                UnitOfMeasure = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                GNDivisionId = table.Column<int>(type: "int", nullable: true),
                Priority = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmergencyRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmergencyRequests_CrisisReports_CrisisReportId",
                    column: x => x.CrisisReportId,
                    principalTable: "CrisisReports",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmergencyRequests_GNDivisions_GNDivisionId",
                    column: x => x.GNDivisionId,
                    principalTable: "GNDivisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ResourceTypes",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                NameEnglish = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameSinhala = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameTamil = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                UnitOfMeasure = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ResourceInventories",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ResourceTypeId = table.Column<int>(type: "int", nullable: false),
                QuantityAvailable = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                StorageLocation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                GNDivisionId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceInventories", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceInventories_GNDivisions_GNDivisionId",
                    column: x => x.GNDivisionId,
                    principalTable: "GNDivisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResourceInventories_ResourceTypes_ResourceTypeId",
                    column: x => x.ResourceTypeId,
                    principalTable: "ResourceTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ResourceAllocations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                ResourceInventoryId = table.Column<int>(type: "int", nullable: false),
                QuantityAllocated = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ApprovalNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                AllocatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResourceAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_ResourceAllocations_EmergencyRequests_EmergencyRequestId",
                    column: x => x.EmergencyRequestId,
                    principalTable: "EmergencyRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResourceAllocations_ResourceInventories_ResourceInventoryId",
                    column: x => x.ResourceInventoryId,
                    principalTable: "ResourceInventories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EmergencyRequests_CrisisReportId",
            table: "EmergencyRequests",
            column: "CrisisReportId");

        migrationBuilder.CreateIndex(
            name: "IX_EmergencyRequests_GNDivisionId",
            table: "EmergencyRequests",
            column: "GNDivisionId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceAllocations_EmergencyRequestId",
            table: "ResourceAllocations",
            column: "EmergencyRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceAllocations_ResourceInventoryId",
            table: "ResourceAllocations",
            column: "ResourceInventoryId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceInventories_GNDivisionId",
            table: "ResourceInventories",
            column: "GNDivisionId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceInventories_ResourceTypeId",
            table: "ResourceInventories",
            column: "ResourceTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_ResourceTypes_Code",
            table: "ResourceTypes",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ResourceAllocations");

        migrationBuilder.DropTable(
            name: "EmergencyRequests");

        migrationBuilder.DropTable(
            name: "ResourceInventories");

        migrationBuilder.DropTable(
            name: "ResourceTypes");
    }
}
