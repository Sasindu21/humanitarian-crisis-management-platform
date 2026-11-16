
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options
    ) : base(options)
    {
    }

    public DbSet<CrisisReport> CrisisReports
        => Set<CrisisReport>();
}
