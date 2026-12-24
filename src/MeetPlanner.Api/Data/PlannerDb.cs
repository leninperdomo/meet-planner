using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MeetPlanner.Api.Data;

public class PlannerDb(DbContextOptions<PlannerDb> options, IHttpContextAccessor http) 
    : IdentityUserContext<AppUser>(options), IDataProtectionKeyContext
{
    public DbSet<TrainingSet> Sets => Set<TrainingSet>();
    public DbSet<Meet> Meets => Set<Meet>();

    /// <summary>The keys that protect sign-in cookies. Kept here so a restart does not sign everyone out.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    private string CurrentUserId => http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        base.ConfigureConventions(builder);
        // Names in the database stay readable and survive reordering the enums.
        builder.Properties<Lift>().HaveConversion<string>().HaveMaxLength(10);
        builder.Properties<WeightUnit>().HaveConversion<string>().HaveMaxLength(2);
        builder.Properties<AttemptResult>().HaveConversion<string>().HaveMaxLength(10);
        // Four decimals keep a weight entered in pounds exact when shown again.
        builder.Properties<decimal>().HavePrecision(8, 4);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<TrainingSet>(set =>
        {
            set.Property(s => s.Notes).HasMaxLength(500);
            set.HasIndex(s => new { s.UserId, s.Lift, s.PerformedOn });
            set.HasOne<AppUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            // Every query is limited to the signed-in account, so an endpoint cannot forget to check.
            set.HasQueryFilter(s => s.UserId == CurrentUserId);
        });
        model.Entity<Meet>(meet =>
        {
            meet.Property(m => m.Name).HasMaxLength(100);
            meet.HasOne<AppUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            meet.HasQueryFilter(m => m.UserId == CurrentUserId);
        });
        model.Entity<Attempt>().HasIndex(a => new { a.MeetId, a.Lift, a.Number }).IsUnique();
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<IOwned>().Where(e => e.State == EntityState.Added && e.Entity.UserId == ""))
            entry.Entity.UserId = CurrentUserId;
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
