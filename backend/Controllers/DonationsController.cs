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
[Route("api/donations")]
public sealed class DonationsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("campaigns")]
    [EndpointSummary("List donation campaigns and progress")]
    public async Task<IActionResult> Campaigns(CancellationToken ct)
    {
        var staff = User.InAnyRole(OperationsAccess.Funding);
        var campaignsQuery = db.DonationCampaigns.AsNoTracking();
        if (!staff)
            campaignsQuery = campaignsQuery.Where(row => row.Status == "Active" || row.Status == "Closed");
        var campaigns = (await campaignsQuery.ToListAsync(ct))
            .OrderByDescending(row => row.StartsAt).ThenBy(row => row.Id).ToList();
        var ids = campaigns.Select(row => row.Id).ToArray();
        if (ids.Length == 0) return Ok(Array.Empty<DonationCampaignResponse>());

        var financialProgress = await db.DonationRecords.AsNoTracking()
            .Where(row => row.CampaignId.HasValue && ids.Contains(row.CampaignId.Value)
                && row.Kind == "Monetary" && row.Status == "Received")
            .GroupBy(row => row.CampaignId)
            .Select(group => new { CampaignId = group.Key!.Value, Amount = group.Sum(row => row.Quantity) })
            .ToDictionaryAsync(row => row.CampaignId, row => row.Amount, ct);
        var materialProgress = await db.DonationMovements.AsNoTracking()
            .Where(row => row.Kind == "Collected" && row.DonationRecord.CampaignId.HasValue
                && ids.Contains(row.DonationRecord.CampaignId.Value))
            .GroupBy(row => row.DonationRecord.CampaignId)
            .Select(group => new { CampaignId = group.Key!.Value, Amount = group.Sum(row => row.Quantity) })
            .ToDictionaryAsync(row => row.CampaignId, row => row.Amount, ct);

        return Ok(campaigns.Select(row => ToCampaignResponse(row,
            row.Kind == "Monetary"
                ? financialProgress.GetValueOrDefault(row.Id)
                : materialProgress.GetValueOrDefault(row.Id), staff)));
    }

    [HttpGet("campaigns/{id:int}")]
    [EndpointSummary("Get a donation campaign")]
    public async Task<IActionResult> CampaignById(int id, CancellationToken ct)
    {
        var campaign = await db.DonationCampaigns.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (campaign is null || (!User.InAnyRole(OperationsAccess.Funding) && campaign.Status != "Active" && campaign.Status != "Closed"))
            return NotFound();
        var progress = await CampaignProgress(id, campaign.Kind, ct);
        return Ok(ToCampaignResponse(campaign, progress, User.InAnyRole(OperationsAccess.Funding)));
    }

    [HttpPost("campaigns")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("Create a donation campaign for administrative review")]
    [EndpointDescription("Campaigns remain pending until an administrator approves them. This endpoint records a campaign only; it does not collect or process payments.")]
    public async Task<IActionResult> CreateCampaign(CampaignInput input, CancellationToken ct)
    {
        var validation = ValidateUnit(input.Kind, input.TargetUnit);
        if (validation is not null) return BadRequest(new { message = validation });
        if (input.EndsAt <= DateTimeOffset.UtcNow || input.EndsAt <= input.StartsAt)
            return BadRequest(new { message = "Choose a campaign end in the future and after its start." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var campaign = new DonationCampaign
        {
            Name = input.Name.Trim(),
            Description = input.Description.Trim(),
            Kind = input.Kind,
            TargetAmount = input.TargetAmount,
            TargetUnit = NormalizeUnit(input.Kind, input.TargetUnit),
            StartsAt = input.StartsAt,
            EndsAt = input.EndsAt,
            Status = "PendingApproval",
            CreatedBy = User.ActorId(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.DonationCampaigns.Add(campaign);
        await db.SaveChangesAsync(ct);
        AddAudit("Campaign", campaign.Id, "Created", "", campaign.CreatedAt);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return CreatedAtAction(nameof(CampaignById), new { id = campaign.Id }, ToCampaignResponse(campaign, 0, staff: true));
    }

    [HttpPut("campaigns/{id:int}/review")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Approve or reject a donation campaign")]
    public async Task<IActionResult> ReviewCampaign(int id, ReviewInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var campaign = await db.DonationCampaigns.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (campaign is null) return NotFound();
        if (campaign.Status != "PendingApproval")
            return Conflict(new { message = "Only pending campaigns can be reviewed." });
        if (input.Action == "Approve" && campaign.EndsAt <= DateTimeOffset.UtcNow)
            return Conflict(new { message = "An expired campaign cannot be approved." });

        var now = DateTimeOffset.UtcNow;
        campaign.Status = input.Action == "Approve" ? "Active" : "Rejected";
        campaign.ReviewedBy = User.ActorId();
        campaign.ReviewedAt = now;
        campaign.ReviewNote = input.Note.Trim();
        AddAudit("Campaign", campaign.Id, input.Action, input.Note.Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(ToCampaignResponse(campaign, 0, staff: true));
    }

    [HttpPut("campaigns/{id:int}/close")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Close an active donation campaign")]
    public async Task<IActionResult> CloseCampaign(int id, ReceiptInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var campaign = await db.DonationCampaigns.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (campaign is null) return NotFound();
        if (campaign.Status != "Active")
            return Conflict(new { message = "Only active campaigns can be closed." });
        var now = DateTimeOffset.UtcNow;
        campaign.Status = "Closed";
        campaign.ReviewedBy = User.ActorId();
        campaign.ReviewedAt = now;
        campaign.ReviewNote = input.Note.Trim();
        AddAudit("Campaign", campaign.Id, "Closed", input.Note.Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var progress = await CampaignProgress(campaign.Id, campaign.Kind, ct);
        return Ok(ToCampaignResponse(campaign, progress, staff: true));
    }

    [HttpGet("mine")]
    [EndpointSummary("List my donation records")]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await DonationRows(db.DonationRecords.AsNoTracking().Where(row => row.RecordedBy == User.ActorId()), staff: false, ct));

    [HttpGet]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("List donation records for staff review")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await DonationRows(db.DonationRecords.AsNoTracking(), staff: true, ct));

    [HttpPost]
    [EndpointSummary("Register a donation for human review")]
    [EndpointDescription("Registers a financial or material donation record. No financial transaction is processed; new records require staff review.")]
    public async Task<IActionResult> CreateDonation(DonationInput input, CancellationToken ct)
    {
        if (!await db.ReliefOrganizations.AnyAsync(row => row.Id == input.ReliefOrganizationId, ct))
            return BadRequest(new { message = "Choose a registered relief organization." });

        var unit = NormalizeUnit(input.Kind, input.Unit);
        var validation = ValidateUnit(input.Kind, input.Unit);
        if (validation is not null) return BadRequest(new { message = validation });

        DonationCampaign? campaign = null;
        if (input.CampaignId is int campaignId)
        {
            campaign = await db.DonationCampaigns.SingleOrDefaultAsync(row => row.Id == campaignId, ct);
            if (campaign is null || campaign.Status != "Active"
                || campaign.StartsAt > DateTimeOffset.UtcNow || campaign.EndsAt <= DateTimeOffset.UtcNow)
                return BadRequest(new { message = "Choose an active, approved campaign." });
            if (campaign.Kind != input.Kind || !campaign.TargetUnit.Equals(unit, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Donation type and unit must match the selected campaign." });
        }

        if (input.EmergencyRequestId is int requestId
            && !await db.EmergencyRequests.AnyAsync(row => row.Id == requestId
                && (row.Status == "Approved" || row.Status == "InProgress" || row.Status == "Fulfilled"), ct))
            return BadRequest(new { message = "Link to a reviewed assistance request, or leave the request blank." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var donorName = input.DonorName.Trim();
        var description = input.Description.Trim();
        var now = DateTimeOffset.UtcNow;
        var duplicate = await DonationReviewRules.IsPossibleDuplicateAsync(db, input.ReliefOrganizationId,
            donorName, input.Kind, input.Quantity, unit, description, now, ct);
        var duplicateReason = duplicate ? DonationReviewRules.SimilarContributionReason : null;
        var donation = new DonationRecord
        {
            ReliefOrganizationId = input.ReliefOrganizationId,
            DonorName = donorName,
            Campaign = campaign?.Name,
            CampaignId = campaign?.Id,
            Kind = input.Kind,
            Description = input.Description.Trim(),
            Quantity = input.Quantity,
            Unit = unit,
            RecordedBy = User.ActorId(),
            RecordedAt = now,
            EmergencyRequestId = input.EmergencyRequestId,
            Status = "PendingReview",
            IsFlagged = duplicate,
            FlagReason = duplicateReason
        };
        db.DonationRecords.Add(donation);
        await db.SaveChangesAsync(ct);
        AddAudit("Donation", donation.Id, duplicate ? "FlaggedForReview" : "SubmittedForReview",
            duplicateReason ?? "", now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return CreatedAtAction(nameof(GetDonation), new { id = donation.Id },
            new { donation.Id, donation.Status, flaggedForReview = duplicate });
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("Get a donation record")]
    public async Task<IActionResult> GetDonation(int id, CancellationToken ct)
    {
        var staff = User.InAnyRole(OperationsAccess.Funding);
        var actor = staff ? null : User.ActorId();
        var donation = await db.DonationRecords.AsNoTracking()
            .Include(row => row.ReliefOrganization)
            .Include(row => row.Movements)
            .SingleOrDefaultAsync(row => row.Id == id && (staff || row.RecordedBy == actor), ct);
        return donation is null ? NotFound() : Ok(ToDonationResponse(donation, staff));
    }

    [HttpPut("{id:int}/review")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Approve or reject a donation record")]
    [EndpointDescription("Records an administrator's decision and audit note. Flagged contributions remain visible for human review and are never silently rejected.")]
    public async Task<IActionResult> ReviewDonation(int id, ReviewInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var donation = await db.DonationRecords.Include(row => row.ReliefOrganization).Include(row => row.Movements)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (donation is null) return NotFound();
        if (donation.Status != "PendingReview")
            return Conflict(new { message = "Only pending donations can be reviewed." });

        var now = DateTimeOffset.UtcNow;
        donation.Status = input.Action == "Approve" ? "Approved" : "Rejected";
        donation.ReviewedBy = User.ActorId();
        donation.ReviewedAt = now;
        donation.ReviewNote = input.Note.Trim();
        AddAudit("Donation", donation.Id, input.Action, input.Note.Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(ToDonationResponse(donation, staff: true));
    }

    [HttpPut("{id:int}/receipt")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("Record receipt of an approved financial donation")]
    [EndpointDescription("Records a manually confirmed receipt for transparency; it does not initiate a payment, transfer, or refund.")]
    public async Task<IActionResult> RecordReceipt(int id, ReceiptInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var donation = await db.DonationRecords.Include(row => row.ReliefOrganization).Include(row => row.Movements)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (donation is null) return NotFound();
        if (donation.Kind != "Monetary" || donation.Status != "Approved")
            return Conflict(new { message = "Only an approved financial donation can be marked received." });
        var now = DateTimeOffset.UtcNow;
        donation.Status = "Received";
        donation.ReceivedBy = User.ActorId();
        donation.ReceivedAt = now;
        AddAudit("Donation", donation.Id, "ReceiptRecorded", input.Note.Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(ToDonationResponse(donation, staff: true));
    }

    [HttpGet("{id:int}/movements")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("List material collection and distribution records")]
    public async Task<IActionResult> Movements(int id, CancellationToken ct)
    {
        if (!await db.DonationRecords.AnyAsync(row => row.Id == id, ct)) return NotFound();
        return Ok(await db.DonationMovements.AsNoTracking().Where(row => row.DonationRecordId == id)
            .OrderByDescending(row => row.Id)
            .Select(row => new DonationMovementResponse(row.Id, row.Kind, row.Quantity,
                row.EmergencyRequestId, row.RecordedAt, row.Note))
            .ToListAsync(ct));
    }

    [HttpPost("{id:int}/collections")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("Record collected relief supplies")]
    [EndpointDescription("Records a physical collection against an approved material donation. It does not purchase, transfer, or dispatch goods.")]
    public Task<IActionResult> Collect(int id, MovementInput input, CancellationToken ct) =>
        RecordMovement(id, "Collected", input.Quantity, null, input.Note, ct);

    [HttpPost("{id:int}/distributions")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("Record distribution of collected relief supplies")]
    [EndpointDescription("Requires an approved assistance request and previously collected stock. The coordinator explicitly records this operational action.")]
    public Task<IActionResult> Distribute(int id, DistributionInput input, CancellationToken ct) =>
        RecordMovement(id, "Distributed", input.Quantity, input.EmergencyRequestId, input.Note, ct);

    [HttpGet("expenditures")]
    [EndpointSummary("List approved expenditure entries and staff review queue")]
    public async Task<IActionResult> Expenditures(CancellationToken ct)
    {
        var staff = User.InAnyRole(OperationsAccess.Funding);
        var query = db.DonationExpenditures.AsNoTracking();
        if (!staff) query = query.Where(row => row.Status == "Approved");
        return Ok(await query.OrderByDescending(row => row.Id)
            .Select(row => new ExpenditureResponse(row.Id, row.CampaignId, row.EmergencyRequestId,
                row.Amount, row.Currency, row.Description, row.Status, row.RecordedAt, row.ReviewedAt,
                staff ? row.ReviewNote : null))
            .ToListAsync(ct));
    }

    [HttpPost("expenditures")]
    [Authorize(Roles = OperationsAccess.Funding)]
    [EndpointSummary("Record an expenditure for administrative approval")]
    [EndpointDescription("Adds a bookkeeping entry only; no payment is executed. An administrator must approve or reject it.")]
    public async Task<IActionResult> RecordExpenditure(ExpenditureInput input, CancellationToken ct)
    {
        if (input.Currency.Length != 3 || input.Currency.Any(character => character is < 'A' or > 'Z'))
            return BadRequest(new { message = "Use an uppercase three-letter currency code such as LKR." });
        if (input.CampaignId is int campaignId
            && !await db.DonationCampaigns.AnyAsync(row => row.Id == campaignId, ct))
            return BadRequest(new { message = "Campaign does not exist." });
        if (input.EmergencyRequestId is int requestId
            && !await db.EmergencyRequests.AnyAsync(row => row.Id == requestId
                && (row.Status == "Approved" || row.Status == "InProgress" || row.Status == "Fulfilled"), ct))
            return BadRequest(new { message = "Link the expenditure to a reviewed assistance request, or leave it blank." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = DateTimeOffset.UtcNow;
        var expenditure = new DonationExpenditure
        {
            CampaignId = input.CampaignId,
            EmergencyRequestId = input.EmergencyRequestId,
            Amount = input.Amount,
            Currency = input.Currency,
            Description = input.Description.Trim(),
            Status = "PendingApproval",
            RecordedBy = User.ActorId(),
            RecordedAt = now
        };
        db.DonationExpenditures.Add(expenditure);
        await db.SaveChangesAsync(ct);
        AddAudit("Expenditure", expenditure.Id, "SubmittedForApproval", "", now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { expenditure.Id, expenditure.Status });
    }

    [HttpPut("expenditures/{id:int}/review")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Approve or reject an expenditure entry")]
    public async Task<IActionResult> ReviewExpenditure(int id, ReviewInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var expenditure = await db.DonationExpenditures.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (expenditure is null) return NotFound();
        if (expenditure.Status != "PendingApproval")
            return Conflict(new { message = "Only pending expenditure entries can be reviewed." });
        var now = DateTimeOffset.UtcNow;
        expenditure.Status = input.Action == "Approve" ? "Approved" : "Rejected";
        expenditure.ReviewedBy = User.ActorId();
        expenditure.ReviewedAt = now;
        expenditure.ReviewNote = input.Note.Trim();
        AddAudit("Expenditure", expenditure.Id, input.Action, input.Note.Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new ExpenditureResponse(expenditure.Id, expenditure.CampaignId, expenditure.EmergencyRequestId,
            expenditure.Amount, expenditure.Currency, expenditure.Description, expenditure.Status,
            expenditure.RecordedAt, expenditure.ReviewedAt, expenditure.ReviewNote));
    }

    [HttpGet("audit")]
    [Authorize(Roles = OperationsAccess.FundingAudit)]
    [EndpointSummary("Review donation, campaign, and expenditure audit events")]
    public async Task<IActionResult> Audit([FromQuery] string? entityType, [FromQuery] int? entityId, CancellationToken ct)
    {
        var query = db.DonationAuditEvents.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(row => row.EntityType == entityType);
        if (entityId.HasValue) query = query.Where(row => row.EntityId == entityId.Value);
        return Ok(await query.OrderByDescending(row => row.Id).Take(500)
            .Select(row => new DonationAuditResponse(row.Id, row.EntityType, row.EntityId, row.Action,
                row.Note, row.ActorId, row.OccurredAt))
            .ToListAsync(ct));
    }

    private async Task<IActionResult> RecordMovement(
        int id, string kind, decimal quantity, int? emergencyRequestId, string note, CancellationToken ct)
    {
        if (decimal.Round(quantity, 2) != quantity)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var donation = await db.DonationRecords.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (donation is null) return NotFound();
        if (donation.Kind != "Material" || donation.Status is not ("Approved" or "PartiallyCollected" or "Collected" or "PartiallyDistributed"))
            return Conflict(new { message = "Only approved material donations can be collected or distributed." });
        if (kind == "Distributed" && emergencyRequestId is int requestId
            && !await db.EmergencyRequests.AnyAsync(row => row.Id == requestId
                && (row.Status == "Approved" || row.Status == "InProgress"), ct))
            return Conflict(new { message = "A coordinator must approve the assistance request before distribution." });
        if (kind == "Distributed" && emergencyRequestId is null)
            return BadRequest(new { message = "Select an approved assistance request for distribution." });

        var collected = await db.DonationMovements.Where(row => row.DonationRecordId == id && row.Kind == "Collected")
            .SumAsync(row => (decimal?)row.Quantity, ct) ?? 0m;
        var distributed = await db.DonationMovements.Where(row => row.DonationRecordId == id && row.Kind == "Distributed")
            .SumAsync(row => (decimal?)row.Quantity, ct) ?? 0m;
        if (kind == "Collected" && collected + quantity > donation.Quantity)
            return Conflict(new { message = "Collection cannot exceed the registered material quantity." });
        if (kind == "Distributed" && distributed + quantity > collected)
            return Conflict(new { message = "Distribution cannot exceed supplies already collected." });

        var now = DateTimeOffset.UtcNow;
        db.DonationMovements.Add(new DonationMovement
        {
            DonationRecordId = id,
            Kind = kind,
            Quantity = quantity,
            EmergencyRequestId = emergencyRequestId,
            RecordedBy = User.ActorId(),
            RecordedAt = now,
            Note = note.Trim()
        });
        var totalCollected = kind == "Collected" ? collected + quantity : collected;
        var totalDistributed = kind == "Distributed" ? distributed + quantity : distributed;
        donation.Status = totalDistributed >= donation.Quantity
            ? "Distributed"
            : totalDistributed > 0
                ? "PartiallyDistributed"
                : totalCollected >= donation.Quantity ? "Collected" : "PartiallyCollected";
        AddAudit("Donation", donation.Id, kind, $"{quantity:0.##} {donation.Unit}. {note.Trim()}".Trim(), now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(StatusCodes.Status201Created,
            new { donationId = id, kind, quantity, donation.Unit, status = donation.Status, recordedAt = now });
    }

    private async Task<object[]> DonationRows(IQueryable<DonationRecord> query, bool staff, CancellationToken ct)
    {
        var rows = await query.Include(row => row.ReliefOrganization).Include(row => row.Movements)
            .OrderByDescending(row => row.Id).Take(500).ToListAsync(ct);
        return rows.Select(row => ToDonationResponse(row, staff)).Cast<object>().ToArray();
    }

    private static DonationResponse ToDonationResponse(DonationRecord row, bool staff) =>
        new(row.Id, row.ReliefOrganizationId, row.ReliefOrganization.Name, row.DonorName, row.Campaign,
            row.CampaignId, row.Kind, row.Description, row.Quantity, row.Unit, row.EmergencyRequestId,
            row.Status ?? "RecordedLegacy", row.RecordedAt,
            row.Movements.Where(movement => movement.Kind == "Collected").Sum(movement => movement.Quantity),
            row.Movements.Where(movement => movement.Kind == "Distributed").Sum(movement => movement.Quantity),
            staff && row.IsFlagged == true, staff ? row.FlagReason : null,
            staff ? row.ReviewNote : null);

    private void AddAudit(string entityType, int entityId, string action, string note, DateTimeOffset now) =>
        db.DonationAuditEvents.Add(new DonationAuditEvent
        {
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            Note = note,
            ActorId = User.ActorId(),
            OccurredAt = now
        });

    private static DonationCampaignResponse ToCampaignResponse(
        DonationCampaign campaign, decimal progress, bool staff = false)
    {
        var status = campaign.Status == "Active"
            ? campaign.StartsAt > DateTimeOffset.UtcNow ? "Scheduled"
                : campaign.EndsAt <= DateTimeOffset.UtcNow ? "Expired" : "Active"
            : campaign.Status;
        return new DonationCampaignResponse(campaign.Id, campaign.Name, campaign.Description, campaign.Kind,
            campaign.TargetAmount, campaign.TargetUnit, campaign.StartsAt, campaign.EndsAt, status, progress,
            Math.Min(100, (double)(progress / campaign.TargetAmount * 100)), staff ? campaign.ReviewNote : null);
    }

    private static string? ValidateUnit(string kind, string unit)
    {
        if (kind == "Monetary")
            return unit.Length == 3 && unit.All(character => character is >= 'A' and <= 'Z')
                ? null : "Use an uppercase three-letter currency code such as LKR.";
        return string.IsNullOrWhiteSpace(unit) ? "Enter the material unit." : null;
    }

    private static string NormalizeUnit(string kind, string unit) =>
        kind == "Monetary" ? unit.Trim().ToUpperInvariant() : unit.Trim();

    private async Task<decimal> CampaignProgress(int id, string kind, CancellationToken ct) =>
        kind == "Monetary"
            ? await db.DonationRecords.AsNoTracking()
                .Where(row => row.CampaignId == id && row.Kind == "Monetary" && row.Status == "Received")
                .SumAsync(row => (decimal?)row.Quantity, ct) ?? 0m
            : await db.DonationMovements.AsNoTracking()
                .Where(row => row.DonationRecord.CampaignId == id && row.Kind == "Collected")
                .SumAsync(row => (decimal?)row.Quantity, ct) ?? 0m;

    /// <summary>Payload for creating a donation campaign with a measurable target.</summary>
    public sealed record CampaignInput(
        [Required, StringLength(150)] string Name,
        [Required, StringLength(2000)] string Description,
        [Required, RegularExpression("^(Monetary|Material)$")] string Kind,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal TargetAmount,
        [Required, StringLength(30)] string TargetUnit,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt);

    /// <summary>Payload for registering a financial or material donation.</summary>
    public sealed record DonationInput(
        [Range(1, int.MaxValue)] int ReliefOrganizationId,
        [Required, StringLength(150)] string DonorName,
        [Range(1, int.MaxValue)] int? CampaignId,
        [Required, RegularExpression("^(Monetary|Material)$")] string Kind,
        [Required, StringLength(200)] string Description,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [Required, StringLength(30)] string Unit,
        [Range(1, int.MaxValue)] int? EmergencyRequestId);

    /// <summary>Payload for an administrator's approval or rejection decision.</summary>
    public sealed record ReviewInput(
        [Required, RegularExpression("^(Approve|Reject)$")] string Action,
        [Required, StringLength(500, MinimumLength = 5)] string Note);

    /// <summary>Payload for recording a manual, non-transactional receipt confirmation.</summary>
    public sealed record ReceiptInput([Required, StringLength(500, MinimumLength = 3)] string Note);

    /// <summary>Payload for recording collected supplies.</summary>
    public sealed record MovementInput(
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [Required, StringLength(500)] string Note);

    /// <summary>Payload for recording supply distribution to an approved request.</summary>
    public sealed record DistributionInput(
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [Range(1, int.MaxValue)] int EmergencyRequestId,
        [Required, StringLength(500)] string Note);

    /// <summary>Payload for creating a bookkeeping expenditure entry.</summary>
    public sealed record ExpenditureInput(
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Amount,
        [Required, RegularExpression("^[A-Z]{3}$")] string Currency,
        [Required, StringLength(500)] string Description,
        [Range(1, int.MaxValue)] int? CampaignId,
        [Range(1, int.MaxValue)] int? EmergencyRequestId);

    /// <summary>Represents a donation campaign and its confirmed progress.</summary>
    public sealed record DonationCampaignResponse(
        int Id, string Name, string Description, string Kind, decimal TargetAmount, string TargetUnit,
        DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, decimal ProgressAmount,
        double ProgressPercent, string? ReviewNote);

    /// <summary>Represents a registered donation and recorded supply movements.</summary>
    public sealed record DonationResponse(
        int Id, int ReliefOrganizationId, string OrganizationName, string DonorName, string? Campaign,
        int? CampaignId, string Kind, string Description, decimal Quantity, string Unit,
        int? EmergencyRequestId, string Status, DateTimeOffset RecordedAt, decimal CollectedQuantity,
        decimal DistributedQuantity, bool FlaggedForReview, string? FlagReason, string? ReviewNote);

    /// <summary>Represents one collection or distribution movement.</summary>
    public sealed record DonationMovementResponse(
        int Id, string Kind, decimal Quantity, int? EmergencyRequestId, DateTimeOffset RecordedAt, string Note);

    /// <summary>Represents a recorded expense and its approval state.</summary>
    public sealed record ExpenditureResponse(
        int Id, int? CampaignId, int? EmergencyRequestId, decimal Amount, string Currency,
        string Description, string Status, DateTimeOffset RecordedAt, DateTimeOffset? ReviewedAt, string? ReviewNote);

    /// <summary>Represents an administrative audit event for a donation workflow.</summary>
    public sealed record DonationAuditResponse(
        int Id, string EntityType, int EntityId, string Action, string Note, string ActorId, DateTimeOffset OccurredAt);
}
