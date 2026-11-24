using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Operations;

internal static class DonationReviewRules
{
    internal const string SimilarContributionReason =
        "A similar contribution from this donor was recorded for the organization within 24 hours.";

    internal static async Task<bool> IsPossibleDuplicateAsync(
        ApplicationDbContext db,
        int organizationId,
        string donorName,
        string kind,
        decimal quantity,
        string unit,
        string description,
        DateTimeOffset recordedAt,
        CancellationToken cancellationToken)
    {
        var cutoff = recordedAt.AddHours(-24);
        var candidates = await db.DonationRecords.AsNoTracking()
            .Where(row => row.ReliefOrganizationId == organizationId
                && row.Kind == kind
                && row.Quantity == quantity
                && row.Unit.ToLower() == unit.ToLower()
                && row.DonorName.ToLower() == donorName.ToLower()
                && row.Status != "Rejected")
            .OrderByDescending(row => row.Id)
            .Take(500)
            .Select(row => new { row.Description, row.RecordedAt })
            .ToListAsync(cancellationToken);

        var normalizedDescription = NormalizeDescription(description);
        return candidates.Any(candidate => candidate.RecordedAt >= cutoff
            && NormalizeDescription(candidate.Description).Equals(normalizedDescription, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeDescription(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
