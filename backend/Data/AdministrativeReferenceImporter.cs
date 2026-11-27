using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Data;

/// <summary>
/// Imports DS and GN divisions from the bundled COD-AB v03 reference file (see Data/Reference/README.md).
/// Idempotent: only codes that are not already present are inserted, and existing rows are never changed.
/// </summary>
public sealed class AdministrativeReferenceImporter(ApplicationDbContext db, TimeProvider clock)
{
    public const string SourceUrl = "https://data.humdata.org/dataset/cod-ab-lka";
    public const string FileName = "lka-ds-gn-cod-ab-v03.csv";

    public sealed record Result(int DsInserted, int GnInserted, int GnUnverified, int DsExisting, int GnExisting,
        IReadOnlyList<string> UnmatchedDistricts, int GnTamilFilled = 0);

    public sealed record Row(string Level, string PCode, string ParentPCode, string District,
        string NameEnglish, string? NameSinhala, string? NameTamil, string? Flag);

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Data", "Reference", FileName);

    public static IEnumerable<Row> Read(string path)
    {
        using var reader = new StreamReader(path, System.Text.Encoding.UTF8);
        var header = reader.ReadLine();
        if (header != "Level,PCode,ParentPCode,District,NameEnglish,NameSinhala,NameTamil,Flag")
            throw new InvalidDataException("Unexpected reference file header.");
        while (reader.ReadLine() is { } line)
        {
            var fields = ParseCsvLine(line);
            if (fields.Count != 8) throw new InvalidDataException($"Malformed reference row: {fields.FirstOrDefault()}");
            static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
            yield return new Row(fields[0], fields[1], fields[2], fields[3], fields[4],
                Optional(fields[5]), Optional(fields[6]), Optional(fields[7]));
        }
    }

    public async Task<Result> ImportAsync(string adminUserId, string? path = null, CancellationToken ct = default)
    {
        var rows = Read(path ?? DefaultPath).ToList();
        // A one-off import of about 14,000 divisions and their Tamil names; allow longer than the default 30 s.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        var now = clock.GetUtcNow();
        var districts = await db.Districts.AsNoTracking()
            .ToDictionaryAsync(row => row.NameEnglish, row => row.Id, StringComparer.OrdinalIgnoreCase, ct);
        var unmatched = rows.Where(row => row.Level == "DS" && !districts.ContainsKey(row.District))
            .Select(row => row.District).Distinct().Order().ToList();
        if (unmatched.Count > 0)
            return new Result(0, 0, 0, 0, 0, unmatched);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var dsByCode = await db.DSDivisions.AsNoTracking().ToDictionaryAsync(row => row.Code, row => row.Id, ct);
        var dsExisting = dsByCode.Count;
        var newDs = new List<DSDivision>();
        foreach (var row in rows.Where(row => row.Level == "DS" && !dsByCode.ContainsKey(row.PCode)))
        {
            newDs.Add(new DSDivision
            {
                Code = row.PCode,
                NameEnglish = row.NameEnglish,
                NameSinhala = row.NameSinhala ?? throw new InvalidDataException($"DS {row.PCode} has no Sinhala name."),
                NameTamil = row.NameTamil ?? throw new InvalidDataException($"DS {row.PCode} has no Tamil name."),
                DistrictId = districts[row.District],
                OfficialSourceUrl = SourceUrl,
                IsOfficiallyVerified = true,
                VerifiedBy = adminUserId,
                VerifiedAt = now,
            });
        }
        db.DSDivisions.AddRange(newDs);
        await db.SaveChangesAsync(ct);
        foreach (var division in newDs) dsByCode[division.Code] = division.Id;

        var existingGn = (await db.GNDivisions.AsNoTracking().Select(row => row.Code).ToListAsync(ct)).ToHashSet();
        var gnExisting = existingGn.Count;
        var inserted = 0;
        var unverified = 0;
        var previousDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var batch in rows.Where(row => row.Level == "GN" && !existingGn.Contains(row.PCode)).Chunk(1000))
            {
                foreach (var row in batch)
                {
                    if (!dsByCode.TryGetValue(row.ParentPCode, out var dsId))
                        throw new InvalidDataException($"GN {row.PCode} references unknown DS {row.ParentPCode}.");
                    var verified = row.Flag is null;
                    db.GNDivisions.Add(new GNDivision
                    {
                        Code = row.PCode,
                        NameEnglish = row.NameEnglish,
                        NameSinhala = row.NameSinhala,
                        NameTamil = row.NameTamil,
                        DSDivisionId = dsId,
                        OfficialSourceUrl = SourceUrl,
                        IsOfficiallyVerified = verified,
                        VerifiedBy = verified ? adminUserId : null,
                        VerifiedAt = verified ? now : null,
                    });
                    inserted++;
                    if (!verified) unverified++;
                }
                db.ChangeTracker.DetectChanges();
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = previousDetect;
        }
        var tamilFilled = await FillOfficialGnTamilNamesAsync(ct);
        await transaction.CommitAsync(ct);
        return new Result(newDs.Count, inserted, unverified, dsExisting, gnExisting, [], tamilFilled);
    }

    /// <summary>
    /// Fills missing GN Tamil names from the matched MOHA register (see <see cref="GnTamilNameReference"/>).
    /// A name is written only when the code matches, the English name is identical and no Tamil name is recorded.
    /// </summary>
    public async Task<int> FillOfficialGnTamilNamesAsync(CancellationToken ct = default)
    {
        if (db.Database.IsSqlServer())
        {
            // Set-based, a few statements instead of one UPDATE per GN division.
            var updated = 0;
            foreach (var sql in GnTamilNameReference.FillStatements())
                updated += await db.Database.ExecuteSqlRawAsync(sql, ct);
            return updated;
        }
        var official = GnTamilNameReference.Load().ToDictionary(row => row.Code, StringComparer.Ordinal);
        var filled = 0;
        foreach (var codes in official.Keys.Chunk(1000))
        {
            var candidates = await db.GNDivisions.Where(row => codes.Contains(row.Code)).ToListAsync(ct);
            foreach (var division in candidates)
            {
                var row = official[division.Code];
                if (!string.IsNullOrWhiteSpace(division.NameTamil)
                    || !string.Equals(division.NameEnglish, row.NameEnglish, StringComparison.Ordinal)) continue;
                division.NameTamil = row.NameTamil;
                filled++;
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        return filled;
    }

    internal static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var index = 0; index < line.Length; index++)
        {
            var ch = line[index];
            if (quoted)
            {
                if (ch == '"' && index + 1 < line.Length && line[index + 1] == '"') { current.Append('"'); index++; }
                else if (ch == '"') quoted = false;
                else current.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(ch);
        }
        fields.Add(current.ToString());
        return fields;
    }
}
