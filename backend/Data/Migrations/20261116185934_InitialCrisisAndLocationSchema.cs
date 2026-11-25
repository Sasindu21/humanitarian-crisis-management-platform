using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261116185934_InitialCrisisAndLocationSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CrisisReports",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CrisisType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Severity = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AffectedPeople = table.Column<int>(type: "int", nullable: false),
                ReportedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CrisisReports", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Provinces",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                NameEnglish = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NameSinhala = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NameTamil = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Provinces", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Districts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                NameEnglish = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NameSinhala = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                NameTamil = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ProvinceId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Districts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Districts_Provinces_ProvinceId",
                    column: x => x.ProvinceId,
                    principalTable: "Provinces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DSDivisions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                NameEnglish = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameSinhala = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameTamil = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                DistrictId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DSDivisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_DSDivisions_Districts_DistrictId",
                    column: x => x.DistrictId,
                    principalTable: "Districts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "GNDivisions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                NameEnglish = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameSinhala = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                NameTamil = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                DSDivisionId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GNDivisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_GNDivisions_DSDivisions_DSDivisionId",
                    column: x => x.DSDivisionId,
                    principalTable: "DSDivisions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Districts_ProvinceId_Code",
            table: "Districts",
            columns: new[] { "ProvinceId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DSDivisions_DistrictId_Code",
            table: "DSDivisions",
            columns: new[] { "DistrictId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GNDivisions_DSDivisionId_Code",
            table: "GNDivisions",
            columns: new[] { "DSDivisionId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Provinces_Code",
            table: "Provinces",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CrisisReports");

        migrationBuilder.DropTable(
            name: "GNDivisions");

        migrationBuilder.DropTable(
            name: "DSDivisions");

        migrationBuilder.DropTable(
            name: "Districts");

        migrationBuilder.DropTable(
            name: "Provinces");
    }
}
