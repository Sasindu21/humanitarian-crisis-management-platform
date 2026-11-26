using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignedCaseWorkerId",
                table: "EmergencyRequests",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CaseWorkflowUpdatedAt",
                table: "EmergencyRequests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEscalated",
                table: "EmergencyRequests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CaseWorkflowEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmergencyRequestId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AssignedCaseWorkerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseWorkflowEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseWorkflowEvents_EmergencyRequests_EmergencyRequestId",
                        column: x => x.EmergencyRequestId,
                        principalTable: "EmergencyRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyRequests_AssignedCaseWorkerId",
                table: "EmergencyRequests",
                column: "AssignedCaseWorkerId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseWorkflowEvents_EmergencyRequestId_Id",
                table: "CaseWorkflowEvents",
                columns: new[] { "EmergencyRequestId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_EmergencyRequests_AspNetUsers_AssignedCaseWorkerId",
                table: "EmergencyRequests",
                column: "AssignedCaseWorkerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmergencyRequests_AspNetUsers_AssignedCaseWorkerId",
                table: "EmergencyRequests");

            migrationBuilder.DropTable(
                name: "CaseWorkflowEvents");

            migrationBuilder.DropIndex(
                name: "IX_EmergencyRequests_AssignedCaseWorkerId",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "AssignedCaseWorkerId",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "CaseWorkflowUpdatedAt",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "IsEscalated",
                table: "EmergencyRequests");
        }
    }
}
