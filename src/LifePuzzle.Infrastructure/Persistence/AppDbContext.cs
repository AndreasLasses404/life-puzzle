using LifePuzzle.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using LifePuzzle.Domain.Pantry;
using LifePuzzle.Domain.Schedule;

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

    public DbSet<GroceryList> GroceryLists => Set<GroceryList>();

    public DbSet<GroceryItem> GroceryItems => Set<GroceryItem>();

    public DbSet<GroceryCategory> GroceryCategories => Set<GroceryCategory>();

    public DbSet<PantryItem> PantryItems => Set<PantryItem>();

    public DbSet<ScheduleEvent> ScheduleEvents => Set<ScheduleEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAuditableEntities();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException exception) when (IsConflict(exception))
        {
            throw ToConflict(exception);
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAuditableEntities();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsConflict(exception))
        {
            throw ToConflict(exception);
        }
    }

    // Lost races: a unique index was hit, a row changed/disappeared since it was read, or a row it points to
    // (or that points to it) was deleted/added concurrently, which Postgres reports as a foreign key violation.
    private static bool IsConflict(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation,
        };

    private static PersistenceConflictException ToConflict(DbUpdateException exception) =>
        new("The change conflicts with a concurrent change.", exception);

    private void StampAuditableEntities()
    {
        var utcNow = _timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(nameof(AuditableEntity.CreatedAtUtc)).CurrentValue = NormalizeUtc(utcNow);
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(AuditableEntity.UpdatedAtUtc)).CurrentValue = (DateTimeOffset?)NormalizeUtc(utcNow);
                    break;
            }
        }
    }

    private static DateTimeOffset NormalizeUtc(DateTimeOffset value)
    {
        var ticks = value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond;
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }
}
