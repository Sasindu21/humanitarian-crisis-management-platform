using System.ComponentModel.DataAnnotations;
using System.Data;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/organizations")]
public sealed class OrganizationsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.ReliefOrganizations.AsNoTracking().OrderBy(row => row.Name).ThenBy(row => row.Id).ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = OperationsAccess.Partners)]
    public async Task<IActionResult> Create(OrganizationInput input, CancellationToken ct)
    {
        string? website = null;
        if (!string.IsNullOrWhiteSpace(input.PublicWebsite))
        {
            if (!Uri.TryCreate(input.PublicWebsite.Trim(), UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0)
                return BadRequest(new { message = "Enter an HTTPS website address." });
            website = input.PublicWebsite.Trim();
        }
        var organization = new ReliefOrganization { Name = input.Name.Trim(), District = input.District.Trim(),
            PublicWebsite = website };
        db.ReliefOrganizations.Add(organization);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, organization);
    }

    [HttpGet("{id:int}/donations")]
    [Authorize(Roles = OperationsAccess.PartnerContributions)]
    public async Task<IActionResult> Donations(int id, CancellationToken ct) =>
        Ok(await db.DonationRecords.AsNoTracking().Where(row => row.ReliefOrganizationId == id)
            .OrderByDescending(row => row.Id)
            .Select(row => new { row.Id, row.DonorName, row.Campaign, row.Kind, row.Description,
                row.Quantity, row.Unit, row.RecordedAt, row.EmergencyRequestId, row.Status,
                FlaggedForReview = row.IsFlagged == true, row.FlagReason })
            .ToListAsync(ct));

    [HttpGet("{id:int}/donations/summary")]
    public async Task<IActionResult> Summary(int id, CancellationToken ct) =>
        Ok(await db.DonationRecords.AsNoTracking().Where(row => row.ReliefOrganizationId == id)
            .GroupBy(row => new { row.Campaign, row.Kind, row.Unit })
            .Select(group => new { group.Key.Campaign, group.Key.Kind, group.Key.Unit, Entries = group.Count() })
            .ToListAsync(ct));

    [HttpPost("{id:int}/donations")]
    [Authorize(Roles = OperationsAccess.PartnerContributions)]
    public async Task<IActionResult> RecordDonation(int id, PartnerDonationInput input, CancellationToken ct)
    {
        if (!await db.ReliefOrganizations.AnyAsync(row => row.Id == id, ct)) return NotFound();
        if (input.EmergencyRequestId is int requestId &&
            !await db.EmergencyRequests.AnyAsync(row => row.Id == requestId &&
                (row.Status == "Approved" || row.Status == "InProgress" || row.Status == "Fulfilled"), ct))
            return BadRequest(new { message = "Link the donation to a reviewed assistance request, or leave the request blank." });
        var unit = input.Unit.Trim();
        if (input.Kind == "Monetary" && (unit.Length != 3 || unit.Any(character => character is < 'A' or > 'Z')))
            return BadRequest(new { message = "Use a three-letter currency code such as LKR." });
        if (decimal.Round(input.Quantity, 2) != input.Quantity)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });
        var donorName = input.DonorName.Trim();
        var description = input.Description.Trim();
        var now = DateTimeOffset.UtcNow;
        var duplicate = await DonationReviewRules.IsPossibleDuplicateAsync(db, id, donorName, input.Kind,
            input.Quantity, unit, description, now, ct);
        var donation = new DonationRecord
        {
            ReliefOrganizationId = id,
            DonorName = donorName,
            Campaign = input.Campaign?.Trim(),
            Kind = input.Kind,
            Quantity = input.Quantity,
            Unit = unit,
            Description = description,
            RecordedBy = User.ActorId(),
            RecordedAt = now,
            EmergencyRequestId = input.EmergencyRequestId,
            Status = "PendingReview",
            IsFlagged = duplicate,
            FlagReason = duplicate ? DonationReviewRules.SimilarContributionReason : null
        };
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.DonationRecords.Add(donation);
        await db.SaveChangesAsync(ct);
        db.DonationAuditEvents.Add(new DonationAuditEvent
        {
            EntityType = "Donation",
            EntityId = donation.Id,
            Action = duplicate ? "FlaggedForReview" : "SubmittedForReview",
            Note = duplicate ? DonationReviewRules.SimilarContributionReason : "",
            ActorId = User.ActorId(),
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Created($"/api/donations/{donation.Id}",
            new { donation.Id, donation.Status, flaggedForReview = duplicate });
    }

    public sealed record OrganizationInput([Required, StringLength(150)] string Name,
        [Required, StringLength(150)] string District, [StringLength(300)] string? PublicWebsite);

    public sealed record PartnerDonationInput([Required, StringLength(150)] string DonorName,
        [StringLength(150)] string? Campaign,
        [Required, RegularExpression("^(Monetary|Material)$")] string Kind,
        [Required, StringLength(200)] string Description,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [Required, StringLength(30)] string Unit,
        [Range(1, int.MaxValue)] int? EmergencyRequestId);
}
