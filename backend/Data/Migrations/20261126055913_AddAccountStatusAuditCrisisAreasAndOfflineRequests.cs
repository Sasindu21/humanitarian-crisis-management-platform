using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountStatusAuditCrisisAreasAndOfflineRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClientRequestId",
                table: "EmergencyRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DistrictId",
                table: "CrisisReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProvinceId",
                table: "CrisisReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeactivatedAt",
                table: "AspNetUsers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdministrativeAuditEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    SubjectUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdministrativeAuditEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyRequests_RequesterUserId_ClientRequestId",
                table: "EmergencyRequests",
                columns: new[] { "RequesterUserId", "ClientRequestId" },
                unique: true,
                filter: "[ClientRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CrisisReports_DistrictId",
                table: "CrisisReports",
                column: "DistrictId");

            migrationBuilder.CreateIndex(
                name: "IX_CrisisReports_ProvinceId",
                table: "CrisisReports",
                column: "ProvinceId");

            migrationBuilder.CreateIndex(
                name: "IX_AdministrativeAuditEvents_OccurredAt",
                table: "AdministrativeAuditEvents",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_AdministrativeAuditEvents_SubjectUserId_OccurredAt",
                table: "AdministrativeAuditEvents",
                columns: new[] { "SubjectUserId", "OccurredAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_CrisisReports_Districts_DistrictId",
                table: "CrisisReports",
                column: "DistrictId",
                principalTable: "Districts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CrisisReports_Provinces_ProvinceId",
                table: "CrisisReports",
                column: "ProvinceId",
                principalTable: "Provinces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrisisReports_Districts_DistrictId",
                table: "CrisisReports");

            migrationBuilder.DropForeignKey(
                name: "FK_CrisisReports_Provinces_ProvinceId",
                table: "CrisisReports");

            migrationBuilder.DropTable(
                name: "AdministrativeAuditEvents");

            migrationBuilder.DropIndex(
                name: "IX_EmergencyRequests_RequesterUserId_ClientRequestId",
                table: "EmergencyRequests");

            migrationBuilder.DropIndex(
                name: "IX_CrisisReports_DistrictId",
                table: "CrisisReports");

            migrationBuilder.DropIndex(
                name: "IX_CrisisReports_ProvinceId",
                table: "CrisisReports");

            migrationBuilder.DropColumn(
                name: "ClientRequestId",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "DistrictId",
                table: "CrisisReports");

            migrationBuilder.DropColumn(
                name: "ProvinceId",
                table: "CrisisReports");

            migrationBuilder.DropColumn(
                name: "DeactivatedAt",
                table: "AspNetUsers");
        }
    }
}
