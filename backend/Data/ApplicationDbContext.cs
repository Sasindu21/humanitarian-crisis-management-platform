
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Data;

public class ApplicationDbContext
    : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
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
    public DbSet<ReliefOrganization> ReliefOrganizations => Set<ReliefOrganization>();
    public DbSet<DonationRecord> DonationRecords => Set<DonationRecord>();
    public DbSet<TriageRecommendation> TriageRecommendations => Set<TriageRecommendation>();
    public DbSet<CaseNotification> CaseNotifications => Set<CaseNotification>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<EmergencyRequest>()
            .HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.RequesterUserId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Shelter>().ToTable(table =>
        {
            table.HasCheckConstraint("CK_Shelters_Occupancy", "[Capacity] > 0 AND [Occupied] >= 0 AND [Occupied] <= [Capacity]");
            table.HasCheckConstraint("CK_Shelters_Coordinates",
                "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN 5.8 AND 10.1 AND [Longitude] BETWEEN 79.4 AND 82)");
        });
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
        modelBuilder.Entity<DonationRecord>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonationRecord>()
            .HasIndex(row => new { row.ReliefOrganizationId, row.RecordedAt });
        modelBuilder.Entity<TriageRecommendation>()
            .HasIndex(row => row.EmergencyRequestId).IsUnique();
        modelBuilder.Entity<TriageRecommendation>()
            .HasOne(row => row.EmergencyRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CaseNotification>()
            .HasIndex(row => new { row.UserId, row.CreatedAt });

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
