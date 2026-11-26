using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanitarianCrisis.Api.Data.Migrations
{
    /// <summary>
    /// Data-only migration: fills missing Sinhala and Tamil names of the 9 provinces and 25 districts from the
    /// Department of Census and Statistics, Statistical Abstract 2023, Table 1.2 (trilingual).
    /// Rows are matched by code; English names, codes, IDs and relationships are not touched, and a name that is
    /// already recorded is never overwritten, so the migration is idempotent and safe on any database.
    /// A database with no provinces/districts yet is unaffected; the administrator import fills names on insert.
    /// </summary>
    public partial class AddOfficialProvinceDistrictNames : Migration
    {
        // Literal values are frozen here on purpose: a migration must not change when application code changes.
        private static readonly (string Table, string Code, string Sinhala, string Tamil)[] Names =
        [
            ("Provinces", "LK-1", "බස්නාහිර", "மேல்"),
            ("Provinces", "LK-2", "මධ්‍යම", "மத்திய"),
            ("Provinces", "LK-3", "දකුණු", "தென்"),
            ("Provinces", "LK-4", "උතුරු", "வட"),
            ("Provinces", "LK-5", "නැගෙනහිර", "கிழக்கு"),
            ("Provinces", "LK-6", "වයඹ", "வடமேல்"),
            ("Provinces", "LK-7", "උතුරු මැද", "வடமத்திய"),
            ("Provinces", "LK-8", "ඌව", "ஊவா"),
            ("Provinces", "LK-9", "සබරගමුව", "சப்ரகமுவ"),
            ("Districts", "LK-11", "කොළඹ", "கொழும்பு"),
            ("Districts", "LK-12", "ගම්පහ", "கம்பஹா"),
            ("Districts", "LK-13", "කළුතර", "களுத்துறை"),
            ("Districts", "LK-21", "මහනුවර", "கண்டி"),
            ("Districts", "LK-22", "මාතලේ", "மாத்தளை"),
            ("Districts", "LK-23", "නුවරඑළිය", "நுவரேலியா"),
            ("Districts", "LK-31", "ගාල්ල", "காலி"),
            ("Districts", "LK-32", "මාතර", "மாத்தறை"),
            ("Districts", "LK-33", "හම්බන්තොට", "அம்பாந்தோட்டை"),
            ("Districts", "LK-41", "යාපනය", "யாழ்ப்பாணம்"),
            ("Districts", "LK-42", "කිලිනොච්චි", "கிளிநொச்சி"),
            ("Districts", "LK-43", "මන්නාරම්", "மன்னார்"),
            ("Districts", "LK-44", "වවුනියා", "வவுனியா"),
            ("Districts", "LK-45", "මුලතිව්", "முல்லைத்தீவு"),
            ("Districts", "LK-51", "මඩකලපුව", "மட்டக்களப்பு"),
            ("Districts", "LK-52", "අම්පාර", "அம்பாறை"),
            ("Districts", "LK-53", "ත්‍රිකුණාමලය", "திருகோணமலை"),
            ("Districts", "LK-61", "කුරුණෑගල", "குருனாகல்"),
            ("Districts", "LK-62", "පුත්තලම", "புத்தளம்"),
            ("Districts", "LK-71", "අනුරාධපුර", "அநுராதபுரம்"),
            ("Districts", "LK-72", "පොළොන්නරුව", "பொலன்னறுவை"),
            ("Districts", "LK-81", "බදුල්ල", "பதுளை"),
            ("Districts", "LK-82", "මොණරාගල", "மொனறாகலை"),
            ("Districts", "LK-91", "රත්නපුර", "இரத்தினபுரி"),
            ("Districts", "LK-92", "කෑගල්ල", "கேகாலை"),
        ];

        private static string Literal(string value) => "N'" + value.Replace("'", "''") + "'";

        // The database collation (SQL_Latin1_General_CP1_CI_AS) gives Sinhala characters no sort weight, so
        // N'යාපනය' = N'' is true there. Emptiness is therefore tested with DATALENGTH and equality with a
        // binary collation; a plain comparison would overwrite or clear recorded Sinhala names.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, code, sinhala, tamil) in Names)
            {
                migrationBuilder.Sql(
                    $"UPDATE [{table}] SET [NameSinhala] = {Literal(sinhala)} " +
                    $"WHERE [Code] = {Literal(code)} AND ([NameSinhala] IS NULL OR DATALENGTH(LTRIM(RTRIM([NameSinhala]))) = 0);");
                migrationBuilder.Sql(
                    $"UPDATE [{table}] SET [NameTamil] = {Literal(tamil)} " +
                    $"WHERE [Code] = {Literal(code)} AND ([NameTamil] IS NULL OR DATALENGTH(LTRIM(RTRIM([NameTamil]))) = 0);");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Clear only the values this migration wrote; names recorded differently are left alone.
            foreach (var (table, code, sinhala, tamil) in Names)
            {
                migrationBuilder.Sql(
                    $"UPDATE [{table}] SET [NameSinhala] = NULL WHERE [Code] = {Literal(code)} AND [NameSinhala] COLLATE Latin1_General_100_BIN2 = {Literal(sinhala)} COLLATE Latin1_General_100_BIN2;");
                migrationBuilder.Sql(
                    $"UPDATE [{table}] SET [NameTamil] = NULL WHERE [Code] = {Literal(code)} AND [NameTamil] COLLATE Latin1_General_100_BIN2 = {Literal(tamil)} COLLATE Latin1_General_100_BIN2;");
            }
        }
    }
}
