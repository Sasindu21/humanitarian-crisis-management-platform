using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <summary>
    /// Data-only correction: Mannar district (LK-43) Sinhala name මන්නාරම් → මන්නාරම, the spelling printed in the
    /// DCS Statistical Abstract 2023 Table 1.2 Mannar DS row and in the Ministry of Home Affairs LIFe code register.
    /// Only the exact previous value is replaced (binary comparison, because the default collation treats Sinhala
    /// text as equal to ''), so the migration is idempotent and leaves any other recorded name untouched.
    /// </summary>
    public partial class CorrectMannarSinhalaName : Migration
    {
        private const string Binary = "Latin1_General_100_BIN2";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                $"UPDATE [Districts] SET [NameSinhala] = N'මන්නාරම' WHERE [Code] = N'LK-43' " +
                $"AND [NameSinhala] COLLATE {Binary} = N'මන්නාරම්' COLLATE {Binary};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                $"UPDATE [Districts] SET [NameSinhala] = N'මන්නාරම්' WHERE [Code] = N'LK-43' " +
                $"AND [NameSinhala] COLLATE {Binary} = N'මන්නාරම' COLLATE {Binary};");
        }
    }
}
