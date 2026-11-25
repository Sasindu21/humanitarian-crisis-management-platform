using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Operations.Triage;

/// <summary>
/// Repository for the AI triage and human-review aggregate. It hides EF Core queries from the
/// controller and acts as the unit of work for one review or assessment.
/// </summary>
public interface ITriageRepository
{
    Task<EmergencyRequest?> FindRequestForAssessmentAsync(int requestId, CancellationToken cancellationToken);
    Task<TriageRecommendation?> FindForReviewAsync(int recommendationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TriageRecommendation>> ListRecentAsync(int take, CancellationToken cancellationToken);

    /// <summary>Adds a recommendation and includes the request in the optimistic-concurrency check.</summary>
    void Add(TriageRecommendation recommendation, EmergencyRequest request);

    /// <summary>Includes the recommendation row version in the concurrency check on save.</summary>
    void MarkReviewed(TriageRecommendation recommendation);

    /// <summary>Raises a requester notice event that is committed with the next save.</summary>
    void RaiseCaseNotice(EmergencyRequest request, string message, string eventKey);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class EfTriageRepository(ApplicationDbContext db) : ITriageRepository
{
    public Task<EmergencyRequest?> FindRequestForAssessmentAsync(int requestId, CancellationToken cancellationToken) =>
        db.EmergencyRequests.Include(row => row.CrisisReport)
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);

    public Task<TriageRecommendation?> FindForReviewAsync(int recommendationId, CancellationToken cancellationToken) =>
        db.TriageRecommendations.Include(row => row.Reviews).Include(row => row.EmergencyRequest)
            .SingleOrDefaultAsync(row => row.Id == recommendationId, cancellationToken);

    public async Task<IReadOnlyList<TriageRecommendation>> ListRecentAsync(int take, CancellationToken cancellationToken) =>
        await db.TriageRecommendations.AsNoTracking().Include(row => row.Reviews)
            .OrderByDescending(row => row.CreatedAt).Take(take)
            .ToListAsync(cancellationToken);

    public void Add(TriageRecommendation recommendation, EmergencyRequest request)
    {
        db.TriageRecommendations.Add(recommendation);
        db.Entry(request).Property(row => row.Status).IsModified = true;
    }

    public void MarkReviewed(TriageRecommendation recommendation) =>
        db.Entry(recommendation).Property(row => row.State).IsModified = true;

    public void RaiseCaseNotice(EmergencyRequest request, string message, string eventKey) =>
        CaseNotices.Add(db, request, message, eventKey);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
