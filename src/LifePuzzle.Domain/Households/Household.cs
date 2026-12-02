using LifePuzzle.Domain.Common;

namespace LifePuzzle.Domain.Households;

public sealed class Household : AuditableEntity
{
    public const int MaxNameLength = 200;

    public string Name { get; private set; }

    private Household(Guid id, string name)
        : base(id)
    {
        Name = name;
    }

    // EF Core materialization.
    private Household()
    {
        Name = string.Empty;
    }

    public static Household Create(string name) =>
        new(Guid.NewGuid(), Guard.RequiredText(name, MaxNameLength, "Household name"));

    public void Rename(string name) =>
        Name = Guard.RequiredText(name, MaxNameLength, "Household name");
}
