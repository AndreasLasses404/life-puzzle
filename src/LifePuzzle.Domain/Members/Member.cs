using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.Members;

public sealed class Member : AuditableEntity
{
    public const int MaxNameLength = 200;
    public const int MaxUserIdLength = 128;

    public Guid HouseholdId { get; private set; }

    public string Name { get; private set; }

    public MemberRole Role { get; private set; }

    /// <summary>The Firebase user id of the person this member is, once they have signed in.</summary>
    public string? UserId { get; private set; }

    /// <summary>The linked user's normalized email; used to tell whether an invitee is already a member.</summary>
    public string? UserEmail { get; private set; }

    public bool IsLinked => UserId is not null;

    private Member(Guid id, Guid householdId, string name, MemberRole role)
        : base(id)
    {
        HouseholdId = householdId;
        Name = name;
        Role = role;
    }

    // EF Core materialization.
    private Member()
    {
        Name = string.Empty;
    }

    public static Member Create(Guid householdId, string name, MemberRole role = MemberRole.Member)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainException($"Unknown member role '{role}'.");
        }

        return new Member(Guid.NewGuid(), householdId, Guard.RequiredText(name, MaxNameLength, "Member name"), role);
    }

    public static Member CreateLinked(Guid householdId, string name, MemberRole role, string userId, string userEmail)
    {
        var member = Create(householdId, name, role);
        member.LinkUser(userId, userEmail);
        return member;
    }

    public void Rename(string name) =>
        Name = Guard.RequiredText(name, MaxNameLength, "Member name");

    public void LinkUser(string userId, string userEmail)
    {
        if (IsLinked)
        {
            throw new DomainException("Member is already linked to a user.");
        }

        UserId = Guard.RequiredText(userId, MaxUserIdLength, "User id");
        UserEmail = EmailAddress.Normalize(Guard.RequiredText(userEmail, 320, "User email"));
    }

    public void UnlinkUser()
    {
        if (Role == MemberRole.Owner)
        {
            throw new DomainException("The household owner cannot be unlinked.");
        }

        if (!IsLinked)
        {
            throw new DomainException("Member is not linked to a user.");
        }

        UserId = null;
        UserEmail = null;
    }
}
