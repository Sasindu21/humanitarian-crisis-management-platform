using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdvancedLocationAndMapping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublicLocation",
                table: "ResourceInventories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "ResourceInventories",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "ResourceInventories",
                type: "float",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameTamil",
                table: "Provinces",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "NameSinhala",
                table: "Provinces",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<bool>(
                name: "IsOfficiallyVerified",
                table: "GNDivisions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OfficialSourceUrl",
                table: "GNDivisions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VerifiedAt",
                table: "GNDivisions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedBy",
                table: "GNDivisions",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOfficiallyVerified",
                table: "DSDivisions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "OfficialSourceUrl",
                table: "DSDivisions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VerifiedAt",
                table: "DSDivisions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedBy",
                table: "DSDivisions",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameTamil",
                table: "Districts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "NameSinhala",
                table: "Districts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ResourceInventories_Coordinates",
                table: "ResourceInventories",
                sql: "(([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)) AND ([IsPublicLocation] = 0 OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ResourceInventories_Coordinates",
                table: "ResourceInventories");

            migrationBuilder.DropColumn(
                name: "IsPublicLocation",
                table: "ResourceInventories");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "ResourceInventories");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "ResourceInventories");

            migrationBuilder.DropColumn(
                name: "IsOfficiallyVerified",
                table: "GNDivisions");

            migrationBuilder.DropColumn(
                name: "OfficialSourceUrl",
                table: "GNDivisions");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "GNDivisions");

            migrationBuilder.DropColumn(
                name: "VerifiedBy",
                table: "GNDivisions");

            migrationBuilder.DropColumn(
                name: "IsOfficiallyVerified",
                table: "DSDivisions");

            migrationBuilder.DropColumn(
                name: "OfficialSourceUrl",
                table: "DSDivisions");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "DSDivisions");

            migrationBuilder.DropColumn(
                name: "VerifiedBy",
                table: "DSDivisions");

            migrationBuilder.AlterColumn<string>(
                name: "NameTamil",
                table: "Provinces",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameSinhala",
                table: "Provinces",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameTamil",
                table: "Districts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NameSinhala",
                table: "Districts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }
    }
}
