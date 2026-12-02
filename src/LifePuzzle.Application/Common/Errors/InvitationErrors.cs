namespace LifePuzzle.Application.Common.Errors;

public static class InvitationErrors
{
    public static Error NotFound(Guid invitationId) =>
        Error.NotFound("Invitation.NotFound", $"No invitation was found with id '{invitationId}'.");

    public static Error AlreadyExists() =>
        Error.Conflict("Invitation.AlreadyExists", "This email already has a pending invitation to the household.");

    public static Error AlreadyMember() =>
        Error.Conflict("Invitation.AlreadyMember", "Someone with this email is already a member of the household.");

    public static Error InvalidMember(Guid memberId) =>
        Error.Validation("Invitation.InvalidMember", $"Member '{memberId}' is not an unlinked member of this household.");

    public static Error EmailNotVerified() =>
        Error.Forbidden("Invitation.EmailNotVerified", "Your email address must be verified to use invitations.");
}
