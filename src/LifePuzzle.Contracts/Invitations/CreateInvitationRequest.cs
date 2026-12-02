using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Invitations;

public sealed class CreateInvitationRequest
{
    /// <summary>The Google account email of the person to invite.</summary>
    [Required]
    [EmailAddress]
    [MaxLength(320)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Optional existing, not yet linked member the invitee becomes (keeps that member's history).</summary>
    public Guid? MemberId { get; init; }
}
