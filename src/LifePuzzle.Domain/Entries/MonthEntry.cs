using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Entries;

/// <summary>
/// A single income or expense of one member within a month.
/// </summary>
public sealed class MonthEntry : AuditableEntity
{
    public const int MaxDescriptionLength = 200;

    public Guid MonthId { get; private set; }

    public Guid MemberId { get; private set; }

    public EntryKind Kind { get; private set; }

    public string Description { get; private set; }

    public decimal Amount { get; private set; }

    private MonthEntry(Guid id, Guid monthId, EntryKind kind)
        : base(id)
    {
        MonthId = monthId;
        Kind = kind;
        Description = string.Empty;
    }

    // EF Core materialization.
    private MonthEntry()
    {
        Description = string.Empty;
    }

    public static MonthEntry Create(Guid monthId, EntryKind kind, Guid memberId, string description, decimal amount)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new DomainException($"Unknown entry kind '{kind}'.");
        }

        var entry = new MonthEntry(Guid.NewGuid(), monthId, kind);
        entry.Update(memberId, description, amount);
        return entry;
    }

    public void Update(Guid memberId, string description, decimal amount)
    {
        if (amount <= 0)
        {
            throw new DomainException("Amount must be greater than zero.");
        }

        Description = Guard.RequiredText(description, MaxDescriptionLength, "Description");
        MemberId = memberId;
        Amount = amount;
    }
}
