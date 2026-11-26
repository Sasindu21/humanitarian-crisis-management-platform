using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <summary>
    /// Data-only migration: fills missing GN Tamil names from the Ministry of Home Affairs LIFe code register,
    /// using the matched rows embedded as Data/Reference/lka-gn-tamil-names-moha-lifecode.csv.
    /// A name is written only when the GN code matches, the stored English name is byte-identical to the one the
    /// match was made against, and no Tamil name is recorded. IDs, English and Sinhala names, codes and
    /// relationships are not touched. A database without GN rows yet is unaffected (the administrator DS/GN import
    /// fills the same names). The reference file is versioned; changing it requires a new migration.
    /// </summary>
    public partial class AddMohaGnTamilNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var sql in GnTamilNameReference.FillStatements())
                migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Clear only the exact values this migration wrote; any other recorded Tamil name is kept.
            foreach (var sql in GnTamilNameReference.ClearStatements())
                migrationBuilder.Sql(sql);
        }
    }
}
