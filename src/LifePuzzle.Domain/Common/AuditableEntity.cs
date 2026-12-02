namespace LifePuzzle.Domain.Common;

/// <summary>
/// CreatedAtUtc/UpdatedAtUtc are stamped automatically by the persistence layer
/// (see AppDbContext.SaveChanges) based on each entity's EntityState, not by
/// domain or application code.
/// </summary>
public abstract class AuditableEntity : Entity
{
    public DateTimeOffset CreatedAtUtc { get; protected set; }

    public DateTimeOffset? UpdatedAtUtc { get; protected set; }

    protected AuditableEntity(Guid id)
        : base(id)
    {
    }

    protected AuditableEntity()
    {
    }
}
