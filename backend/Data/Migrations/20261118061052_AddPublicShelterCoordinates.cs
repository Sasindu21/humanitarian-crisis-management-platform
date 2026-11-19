using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261118061052_AddPublicShelterCoordinates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Latitude",
            table: "Shelters",
            type: "float",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Longitude",
            table: "Shelters",
            type: "float",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Shelters_Coordinates",
            table: "Shelters",
            sql: "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Shelters_Coordinates",
            table: "Shelters");

        migrationBuilder.DropColumn(
            name: "Latitude",
            table: "Shelters");

        migrationBuilder.DropColumn(
            name: "Longitude",
            table: "Shelters");
    }
}
