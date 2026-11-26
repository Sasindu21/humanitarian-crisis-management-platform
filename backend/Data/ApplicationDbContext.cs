
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace HumanitarianCrisis.Api.Data;

public class ApplicationDbContext
    : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
        SavingChanges += (_, _) => RecordRequestHistory();
    }

    /// <summary>
    /// Appends a timeline entry for every change to a request's status, priority, escalation or
    /// merge, whichever workflow made it, so the decision history is complete and cannot be skipped.
    /// </summary>
    private void RecordRequestHistory()
    {
        var actor = ActorUserId();
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<EmergencyRequest>().ToList())
        {
            var request = entry.Entity;
            if (entry.State == EntityState.Added)
            {
                Add("Submitted", null, request.Status, null);
                continue;
            }
            if (entry.State != EntityState.Modified) continue;

            Changed(nameof(EmergencyRequest.Status), "StatusChanged", null);
            Changed(nameof(EmergencyRequest.Priority), "PriorityChanged", null);
            if (entry.Property(row => row.IsEscalated).IsModified
                && !Equals(entry.Property(row => row.IsEscalated).OriginalValue, request.IsEscalated))
                Add(request.IsEscalated ? "Escalated" : "EscalationCleared", null, null, request.IsEscalated ? request.EscalationReason : null);
            if (entry.Property(row => row.MergedIntoRequestId).IsModified && request.MergedIntoRequestId is { } target
                && !Equals(entry.Property(row => row.MergedIntoRequestId).OriginalValue, target))
                Add("Merged", null, $"#{target}", null);

            void Changed(string property, string action, string? note)
            {
                var value = entry.Property(property);
                if (value.IsModified && !Equals(value.OriginalValue, value.CurrentValue))
                    Add(action, value.OriginalValue?.ToString(), value.CurrentValue?.ToString(), note);
            }

            void Add(string action, string? from, string? to, string? note) => RequestHistory.Add(new RequestHistoryEntry
            {
                EmergencyRequest = request, Action = action, FromValue = from, ToValue = to, Note = note,
                ActorUserId = actor, OccurredAt = now,
            });
        }
    }

    private string? ActorUserId()
    {
        var services = this.GetService<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptions>()
            .FindExtension<Microsoft.EntityFrameworkCore.Infrastructure.CoreOptionsExtension>()?.ApplicationServiceProvider;
        var accessor = services?.GetService(typeof(Microsoft.AspNetCore.Http.IHttpContextAccessor)) as Microsoft.AspNetCore.Http.IHttpContextAccessor;
        return accessor?.HttpContext?.User.FindFirst("sub")?.Value;
    }

    // Crisis Management
    public DbSet<CrisisReport> CrisisReports
        => Set<CrisisReport>();

    // Location Management
    public DbSet<Province> Provinces
        => Set<Province>();

    public DbSet<District> Districts
        => Set<District>();

    public DbSet<DSDivision> DSDivisions
        => Set<DSDivision>();

    public DbSet<GNDivision> GNDivisions
        => Set<GNDivision>();

    // Resource Management
    public DbSet<ResourceType> ResourceTypes
        => Set<ResourceType>();

    public DbSet<ResourceInventory> ResourceInventories
        => Set<ResourceInventory>();

    public DbSet<EmergencyRequest> EmergencyRequests
        => Set<EmergencyRequest>();

    public DbSet<ResourceAllocation> ResourceAllocations
        => Set<ResourceAllocation>();

    public DbSet<Shelter> Shelters => Set<Shelter>();
    public DbSet<ShelterPlacement> ShelterPlacements => Set<ShelterPlacement>();
    public DbSet<VolunteerProfile> VolunteerProfiles => Set<VolunteerProfile>();
    public DbSet<VolunteerAssignment> VolunteerAssignments => Set<VolunteerAssignment>();
    public DbSet<VolunteerAssignmentAudit> VolunteerAssignmentAudits => Set<VolunteerAssignmentAudit>();
    public DbSet<ReliefOrganization> ReliefOrganizations => Set<ReliefOrganization>();
    public DbSet<DonationCampaign> DonationCampaigns => Set<DonationCampaign>();
    public DbSet<DonationRecord> DonationRecords => Set<DonationRecord>();
    public DbSet<DonationMovement> DonationMovements => Set<DonationMovement>();
    public DbSet<DonationExpenditure> DonationExpenditures => Set<DonationExpenditure>();
    public DbSet<DonationAuditEvent> DonationAuditEvents => Set<DonationAuditEvent>();
    public DbSet<TriageRecommendation> TriageRecommendations => Set<TriageRecommendation>();
    public DbSet<CaseNotification> CaseNotifications => Set<CaseNotification>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<CommunicationDelivery> CommunicationDeliveries => Set<CommunicationDelivery>();
    public DbSet<EmergencyAnnouncement> EmergencyAnnouncements => Set<EmergencyAnnouncement>();
    public DbSet<AssistanceFeedback> AssistanceFeedback => Set<AssistanceFeedback>();
    public DbSet<WebPushSubscription> WebPushSubscriptions => Set<WebPushSubscription>();
    public DbSet<RequestEvidence> RequestEvidence => Set<RequestEvidence>();
    public DbSet<RequestHistoryEntry> RequestHistory => Set<RequestHistoryEntry>();
    public DbSet<ResourceRequest> ResourceRequests => Set<ResourceRequest>();
    public DbSet<AdministrativeAuditEvent> AdministrativeAuditEvents => Set<AdministrativeAuditEvent>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>()
            .Property(user => user.PreferredLanguage).HasMaxLength(2).HasDefaultValue("en");

        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            modelBuilder.Entity<EmergencyRequest>().Property(row => row.Version).ValueGeneratedNever();
            modelBuilder.Entity<TriageRecommendation>().Property(row => row.Version).ValueGeneratedNever();
            modelBuilder.Entity<ResourceRequest>().Property(row => row.Version).ValueGeneratedNever();
        }

        modelBuilder.Entity<EmergencyRequest>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.RequesterUserId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Shelter>().ToTable(table =>
        {
            table.HasCheckConstraint("CK_Shelters_Occupancy", "[Capacity] > 0 AND [Occupied] >= 0 AND [Occupied] <= [Capacity]");
            table.HasCheckConstraint("CK_Shelters_Coordinates",
                "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)");
        });
        modelBuilder.Entity<ResourceInventory>().ToTable(table => table.HasCheckConstraint(
            "CK_ResourceInventories_Coordinates",
            "(([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)) AND ([IsPublicLocation] = 0 OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL))"));
        modelBuilder.Entity<ResourceInventory>().Property(row => row.LastUpdatedAt).IsConcurrencyToken();
        modelBuilder.Entity<ShelterPlacement>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<VolunteerProfile>()
            .HasIndex(row => row.UserId).IsUnique();
        modelBuilder.Entity<VolunteerProfile>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<VolunteerAssignment>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<VolunteerAssignment>()
            .HasIndex(row => new { row.VolunteerProfileId, row.ScheduledStart, row.ScheduledEnd });
        modelBuilder.Entity<VolunteerAssignmentAudit>()
            .HasOne(row => row.VolunteerAssignment).WithMany().HasForeignKey(row => row.VolunteerAssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DonationRecord>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationRecord>()
            .HasOne(row => row.DonationCampaign).WithMany().HasForeignKey(row => row.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationRecord>()
            .HasIndex(row => new { row.ReliefOrganizationId, row.RecordedAt });
        modelBuilder.Entity<DonationRecord>().HasIndex(row => new { row.Status, row.RecordedAt });
        modelBuilder.Entity<DonationRecord>().HasIndex(row => new { row.CampaignId, row.Status });
        modelBuilder.Entity<DonationCampaign>().HasIndex(row => new { row.Status, row.StartsAt, row.EndsAt });
        modelBuilder.Entity<DonationCampaign>().ToTable(table => table.HasCheckConstraint(
            "CK_DonationCampaigns_TargetAndDates", "[TargetAmount] > 0 AND [EndsAt] > [StartsAt]"));
        modelBuilder.Entity<DonationMovement>()
            .HasOne(row => row.DonationRecord).WithMany(row => row.Movements).HasForeignKey(row => row.DonationRecordId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationMovement>()
            .HasOne(row => row.EmergencyRequest).WithMany().HasForeignKey(row => row.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationMovement>().HasIndex(row => new { row.DonationRecordId, row.Kind, row.RecordedAt });
        modelBuilder.Entity<DonationMovement>().ToTable(table => table.HasCheckConstraint(
            "CK_DonationMovements_Quantity", "[Quantity] > 0"));
        modelBuilder.Entity<DonationExpenditure>()
            .HasOne(row => row.Campaign).WithMany().HasForeignKey(row => row.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationExpenditure>()
            .HasOne(row => row.EmergencyRequest).WithMany().HasForeignKey(row => row.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationExpenditure>().HasIndex(row => new { row.Status, row.RecordedAt });
        modelBuilder.Entity<DonationExpenditure>().ToTable(table => table.HasCheckConstraint(
            "CK_DonationExpenditures_Amount", "[Amount] > 0"));
        modelBuilder.Entity<DonationAuditEvent>().HasIndex(row => new { row.EntityType, row.EntityId, row.OccurredAt });
        modelBuilder.Entity<TriageRecommendation>()
            .HasIndex(row => row.EmergencyRequestId).IsUnique();
        modelBuilder.Entity<TriageRecommendation>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CaseNotification>()
            .HasIndex(row => new { row.UserId, row.CreatedAt });
        modelBuilder.Entity<CaseNotification>()
            .HasIndex(row => row.EventKey).IsUnique();
        modelBuilder.Entity<OutboxEvent>()
            .HasIndex(row => new { row.ProcessedAt, row.Id });
        modelBuilder.Entity<OutboxEvent>()
            .HasIndex(row => row.EventKey);

        // One delivery record per event and channel prevents duplicate external messages.
        modelBuilder.Entity<CommunicationDelivery>()
            .HasIndex(row => new { row.EventKey, row.Channel }).IsUnique();
        modelBuilder.Entity<CommunicationDelivery>()
            .HasIndex(row => new { row.RecipientUserId, row.CreatedAt });
        modelBuilder.Entity<EmergencyAnnouncement>()
            .HasIndex(row => new { row.WithdrawnAt, row.PublishedAt });
        modelBuilder.Entity<EmergencyAnnouncement>()
            .HasOne(row => row.District).WithMany().HasForeignKey(row => row.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<EmergencyRequest>()
            .HasOne<EmergencyRequest>().WithMany().HasForeignKey(row => row.MergedIntoRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RequestEvidence>()
            .HasOne<EmergencyRequest>().WithMany().HasForeignKey(row => row.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RequestEvidence>()
            .HasIndex(row => row.EmergencyRequestId);
        modelBuilder.Entity<RequestHistoryEntry>()
            .HasOne(row => row.EmergencyRequest).WithMany().HasForeignKey(row => row.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RequestHistoryEntry>()
            .HasIndex(row => new { row.EmergencyRequestId, row.Id });
        modelBuilder.Entity<ResourceRequest>()
            .HasIndex(row => new { row.Status, row.CreatedAt });
        modelBuilder.Entity<ResourceRequest>()
            .HasOne<ResourceType>().WithMany().HasForeignKey(row => row.ResourceTypeId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ResourceRequest>()
            .HasOne<Shelter>().WithMany().HasForeignKey(row => row.ShelterId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ResourceRequest>()
            .HasOne<EmergencyRequest>().WithMany().HasForeignKey(row => row.EmergencyRequestId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ResourceRequest>()
            .HasOne<ReliefOrganization>().WithMany().HasForeignKey(row => row.ReliefOrganizationId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WebPushSubscription>()
            .HasIndex(row => row.EndpointHash).IsUnique();
        modelBuilder.Entity<WebPushSubscription>()
            .HasIndex(row => row.UserId);
        modelBuilder.Entity<WebPushSubscription>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<AdministrativeAuditEvent>()
            .HasIndex(row => new { row.SubjectUserId, row.OccurredAt });
        modelBuilder.Entity<AdministrativeAuditEvent>()
            .HasIndex(row => row.OccurredAt);
        // Kept separately: the filtered index below cannot serve "my requests" lookups.
        modelBuilder.Entity<EmergencyRequest>().HasIndex(row => row.RequesterUserId);
        modelBuilder.Entity<EmergencyRequest>()
            .HasIndex(row => new { row.RequesterUserId, row.ClientRequestId }).IsUnique()
            .HasFilter("[ClientRequestId] IS NOT NULL");
        modelBuilder.Entity<CrisisReport>()
            .HasOne(row => row.Province).WithMany().HasForeignKey(row => row.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CrisisReport>()
            .HasOne(row => row.District).WithMany().HasForeignKey(row => row.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AssistanceFeedback>()
            .HasIndex(row => row.EmergencyRequestId).IsUnique();
        modelBuilder.Entity<AssistanceFeedback>()
            .HasOne(row => row.EmergencyRequest).WithMany().HasForeignKey(row => row.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // Province Code must be unique
        modelBuilder.Entity<Province>()
            .HasIndex(p => p.Code)
            .IsUnique();

        // District belongs to Province
        modelBuilder.Entity<District>()
            .HasOne(d => d.Province)
            .WithMany()
            .HasForeignKey(d => d.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<District>()
            .HasIndex(d => new { d.ProvinceId, d.Code })
            .IsUnique();

        // DS Division belongs to District
        modelBuilder.Entity<DSDivision>()
            .HasOne(ds => ds.District)
            .WithMany()
            .HasForeignKey(ds => ds.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<DSDivision>()
            .HasIndex(ds => new { ds.DistrictId, ds.Code })
            .IsUnique();

        // GN Division belongs to DS Division
        modelBuilder.Entity<GNDivision>()
            .HasOne(gn => gn.DSDivision)
            .WithMany()
            .HasForeignKey(gn => gn.DSDivisionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<GNDivision>()
            .HasIndex(gn => new { gn.DSDivisionId, gn.Code })
            .IsUnique();

        // Resource Type Code must be unique
        modelBuilder.Entity<ResourceType>()
            .HasIndex(rt => rt.Code)
            .IsUnique();

        // Inventory belongs to Resource Type
        modelBuilder.Entity<ResourceInventory>()
            .HasOne(ri => ri.ResourceType)
            .WithMany()
            .HasForeignKey(ri => ri.ResourceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Inventory may belong to GN Division
        modelBuilder.Entity<ResourceInventory>()
            .HasOne(ri => ri.GNDivision)
            .WithMany()
            .HasForeignKey(ri => ri.GNDivisionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Emergency Request belongs to Crisis Report
        modelBuilder.Entity<EmergencyRequest>()
            .HasOne(er => er.CrisisReport)
            .WithMany()
            .HasForeignKey(er => er.CrisisReportId)
            .OnDelete(DeleteBehavior.Restrict);

        // Emergency Request may belong to GN Division
        modelBuilder.Entity<EmergencyRequest>()
            .HasOne(er => er.GNDivision)
            .WithMany()
            .HasForeignKey(er => er.GNDivisionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Allocation belongs to Emergency Request
        modelBuilder.Entity<ResourceAllocation>()
            .HasOne(ra => ra.EmergencyRequest)
            .WithMany()
            .HasForeignKey(ra => ra.EmergencyRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // Allocation belongs to Resource Inventory
        modelBuilder.Entity<ResourceAllocation>()
            .HasOne(ra => ra.ResourceInventory)
            .WithMany()
            .HasForeignKey(ra => ra.ResourceInventoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
