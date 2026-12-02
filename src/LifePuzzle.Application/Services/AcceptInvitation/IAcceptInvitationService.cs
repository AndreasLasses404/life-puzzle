using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Services.AcceptInvitation;

/// <summary>Joins the household the signed-in user was invited to.</summary>
public interface IAcceptInvitationService : IService<Guid, HouseholdResponse>
{
}
