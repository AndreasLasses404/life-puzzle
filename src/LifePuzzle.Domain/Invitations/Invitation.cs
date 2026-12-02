using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Domain.Invitations;

/// <summary>
/// A pending invitation for whoever signs in with <see cref="Email"/> to join a household,
/// optionally as an existing (not yet linked) member.
/// </summary>
public sealed class Invitation : AuditableEntity
{
    public const int MaxEmailLength = 320;

    public Guid HouseholdId { get; private set; }

    /// <summary>The address as the owner typed it (trimmed), for display.</summary>
    public string Email { get; private set; }

    public string NormalizedEmail { get; private set; }

    public Guid? MemberId { get; private set; }

    public string InvitedByUserId { get; private set; }

    private Invitation(Guid id, Guid householdId, string email, Guid? memberId, string invitedByUserId)
        : base(id)
    {
        HouseholdId = householdId;
        Email = email;
        NormalizedEmail = EmailAddress.Normalize(email);
        MemberId = memberId;
        InvitedByUserId = invitedByUserId;
    }

    // EF Core materialization.
    private Invitation()
    {
        Email = string.Empty;
        NormalizedEmail = string.Empty;
        InvitedByUserId = string.Empty;
    }

    public static Invitation Create(Guid householdId, string email, Guid? memberId, string invitedByUserId) =>
        new(
            Guid.NewGuid(),
            householdId,
            Guard.RequiredText(email, MaxEmailLength, "Email"),
            memberId,
            Guard.RequiredText(invitedByUserId, Member.MaxUserIdLength, "Inviting user id"));

    public bool IsFor(string email) => NormalizedEmail == EmailAddress.Normalize(email);
}
