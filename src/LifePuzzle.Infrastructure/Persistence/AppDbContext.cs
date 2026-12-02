using Microsoft.EntityFrameworkCore;
using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    private readonly TimeProvider _timeProvider;

    public AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider timeProvider)
        : base(options)
    {
        _timeProvider = timeProvider;
    }

    public DbSet<Household> Households => Set<Household>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Month> Months => Set<Month>();

    public DbSet<MonthEntry> MonthEntries => Set<MonthEntry>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAuditableEntities();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAuditableEntities();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampAuditableEntities()
    {
        var utcNow = _timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(nameof(AuditableEntity.CreatedAtUtc)).CurrentValue = utcNow;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(AuditableEntity.UpdatedAtUtc)).CurrentValue = (DateTimeOffset?)utcNow;
                    break;
            }
        }
    }
}
