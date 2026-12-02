using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetInvitations;

public sealed record GetInvitationsRequest(Guid HouseholdId, PagedRequest Paging);
