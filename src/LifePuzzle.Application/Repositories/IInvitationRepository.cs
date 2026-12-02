using LifePuzzle.Domain.Invitations;

namespace LifePuzzle.Application.Repositories;

public interface IInvitationRepository
{
    /// <summary>The tracked invitation, only if it belongs to the household.</summary>
    Task<Invitation?> GetAsync(Guid householdId, Guid invitationId, CancellationToken cancellationToken);

    /// <summary>The tracked invitation regardless of household.</summary>
    Task<Invitation?> GetByIdAsync(Guid invitationId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Invitation> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid householdId, string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>Pending invitations for an email across households, with the household name, oldest first.</summary>
    Task<(IReadOnlyList<(Invitation Invitation, string HouseholdName)> Items, int TotalCount)> GetPagedForEmailAsync(
        string normalizedEmail,
        int skip,
        int take,
        CancellationToken cancellationToken);

    void Add(Invitation invitation);

    void Remove(Invitation invitation);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
