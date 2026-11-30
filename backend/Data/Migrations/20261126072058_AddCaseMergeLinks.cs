using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseMergeLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MergedIntoRequestId",
                table: "EmergencyRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RelatedRequestId",
                table: "CaseWorkflowEvents",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmergencyRequests_MergedIntoRequestId",
                table: "EmergencyRequests",
                column: "MergedIntoRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmergencyRequests_EmergencyRequests_MergedIntoRequestId",
                table: "EmergencyRequests",
                column: "MergedIntoRequestId",
                principalTable: "EmergencyRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmergencyRequests_EmergencyRequests_MergedIntoRequestId",
                table: "EmergencyRequests");

            migrationBuilder.DropIndex(
                name: "IX_EmergencyRequests_MergedIntoRequestId",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "MergedIntoRequestId",
                table: "EmergencyRequests");

            migrationBuilder.DropColumn(
                name: "RelatedRequestId",
                table: "CaseWorkflowEvents");
        }
    }
}
