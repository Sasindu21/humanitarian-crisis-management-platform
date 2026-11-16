
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Crisis Management
    public DbSet<CrisisReport> CrisisReports
        => Set<CrisisReport>();

    // Sri Lanka Location Management
    public DbSet<Province> Provinces
        => Set<Province>();

    public DbSet<District> Districts
        => Set<District>();

    public DbSet<DSDivision> DSDivisions
        => Set<DSDivision>();

    public DbSet<GNDivision> GNDivisions
        => Set<GNDivision>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Province Code must be unique
        modelBuilder.Entity<Province>()
            .HasIndex(p => p.Code)
            .IsUnique();

        // District belongs to a Province
        modelBuilder.Entity<District>()
            .HasOne(d => d.Province)
            .WithMany()
            .HasForeignKey(d => d.ProvinceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<District>()
            .HasIndex(d => new { d.ProvinceId, d.Code })
            .IsUnique();

        // DS Division belongs to a District
        modelBuilder.Entity<DSDivision>()
            .HasOne(ds => ds.District)
            .WithMany()
            .HasForeignKey(ds => ds.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<DSDivision>()
            .HasIndex(ds => new { ds.DistrictId, ds.Code })
            .IsUnique();

        // GN Division belongs to a DS Division
        modelBuilder.Entity<GNDivision>()
            .HasOne(gn => gn.DSDivision)
            .WithMany()
            .HasForeignKey(gn => gn.DSDivisionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<GNDivision>()
            .HasIndex(gn => new { gn.DSDivisionId, gn.Code })
            .IsUnique();
    }
}
