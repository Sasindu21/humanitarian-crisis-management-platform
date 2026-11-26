namespace HumanitarianCrisis.Api.Data;

/// <summary>
/// Official Tamil GN division names from the Ministry of Home Affairs LIFe code register
/// (http://moha.gov.lk:8090/lifecode, GN list per district, retrieved 27 November 2026), matched to this
/// database's COD-AB GN codes. A row is included only when the LIFe code maps to the same GN code, the GN sits
/// under the same DS code, and either the English name (tier A) or the exact Sinhala name (tier B) agrees.
/// Unmatched, conflicting and ambiguous records are listed in Data/Reference/lka-gn-tamil-names-excluded.csv.
/// The file is embedded in the assembly so the data migration and the administrator import read the same rows.
/// </summary>
public static class GnTamilNameReference
{
    public const string SourceUrl = "http://moha.gov.lk:8090/lifecode";
    public const string ResourceName = "HumanitarianCrisis.Api.Reference.lka-gn-tamil-names-moha-lifecode.csv";
    private const string Header = "Code,NameEnglish,NameTamil,LifeCode,MatchTier";

    public sealed record Row(string Code, string NameEnglish, string NameTamil, string LifeCode, string MatchTier);

    // SQL Server's default collation here (SQL_Latin1_General_CP1_CI_AS) gives Sinhala characters no weight, so the
    // statements compare with a binary collation and test emptiness with DATALENGTH.
    private const string Binary = "Latin1_General_100_BIN2";

    private static string Literal(string value) => "N'" + value.Replace("'", "''") + "'";

    private static IEnumerable<string> Batches(Func<string, string> statement)
    {
        foreach (var chunk in Load().Chunk(500))
        {
            var values = new System.Text.StringBuilder();
            foreach (var row in chunk)
            {
                if (values.Length > 0) values.Append(",\n");
                values.Append('(').Append(Literal(row.Code)).Append(", ").Append(Literal(row.NameEnglish))
                    .Append(", ").Append(Literal(row.NameTamil)).Append(')');
            }
            yield return statement(values.ToString());
        }
    }

    /// <summary>
    /// Set-based SQL Server statements that fill a GN Tamil name only where none is recorded and the stored
    /// English name is byte-identical to the one the match was made against.
    /// </summary>
    public static IEnumerable<string> FillStatements() => Batches(values =>
        "UPDATE g SET g.[NameTamil] = v.[NameTamil] FROM [GNDivisions] AS g " +
        $"INNER JOIN (VALUES {values}) AS v([Code], [NameEnglish], [NameTamil]) ON g.[Code] = v.[Code] " +
        "WHERE (g.[NameTamil] IS NULL OR DATALENGTH(LTRIM(RTRIM(g.[NameTamil]))) = 0) " +
        $"AND g.[NameEnglish] COLLATE {Binary} = v.[NameEnglish] COLLATE {Binary};");

    /// <summary>SQL Server statements that clear only the exact Tamil values <see cref="FillStatements"/> writes.</summary>
    public static IEnumerable<string> ClearStatements() => Batches(values =>
        "UPDATE g SET g.[NameTamil] = NULL FROM [GNDivisions] AS g " +
        $"INNER JOIN (VALUES {values}) AS v([Code], [NameEnglish], [NameTamil]) ON g.[Code] = v.[Code] " +
        $"WHERE g.[NameTamil] COLLATE {Binary} = v.[NameTamil] COLLATE {Binary};");

    public static IReadOnlyList<Row> Load()
    {
        using var stream = typeof(GnTamilNameReference).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded reference {ResourceName} is missing.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        if (reader.ReadLine() != Header) throw new InvalidDataException("Unexpected GN Tamil name file header.");
        var rows = new List<Row>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0) continue;
            var fields = AdministrativeReferenceImporter.ParseCsvLine(line);
            if (fields.Count != 5 || fields.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException($"Malformed GN Tamil name row: {fields.FirstOrDefault()}");
            rows.Add(new Row(fields[0], fields[1], fields[2], fields[3], fields[4]));
        }
        return rows;
    }
}
