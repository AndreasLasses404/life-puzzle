using LifePuzzle.Domain.Common;

namespace LifePuzzle.Domain.Members;

public sealed class Member : AuditableEntity
{
    public const int MaxNameLength = 200;

    public Guid HouseholdId { get; private set; }

    public string Name { get; private set; }

    private Member(Guid id, Guid householdId, string name)
        : base(id)
    {
        HouseholdId = householdId;
        Name = name;
    }

    // EF Core materialization.
    private Member()
    {
        Name = string.Empty;
    }

    public static Member Create(Guid householdId, string name) =>
        new(Guid.NewGuid(), householdId, Guard.RequiredText(name, MaxNameLength, "Member name"));

    public void Rename(string name) =>
        Name = Guard.RequiredText(name, MaxNameLength, "Member name");
}
