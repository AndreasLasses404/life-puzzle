using LifePuzzle.Api.Authentication;
using LifePuzzle.Application.Queries.GetHouseholdMembership;
using Microsoft.AspNetCore.SignalR;

namespace LifePuzzle.Api.Realtime;

/// <summary>
/// Pushes a household's shared, frequently changing data (grocery lists, pantry) to its members.
/// Clients only listen: every change is made through the REST endpoints. After connecting (and after
/// every reconnect) a client calls <see cref="JoinHousehold"/> for the household it shows, then
/// refetches over REST to catch up.
/// </summary>
public sealed class HouseholdHub(IGetHouseholdMembershipQuery membershipQuery) : Hub<IHouseholdClient>
{
    public const string Path = RealtimeExtensions.HubsPath + "/households";

    /// <summary>Start receiving the household's events. Fails unless the caller is a member.</summary>
    public async Task JoinHousehold(Guid householdId)
    {
        // The hub is mapped with the authenticated fallback policy, so a user is always present.
        var userId = Context.User?.FindUserId() ?? throw new HubException("Not signed in.");

        var membership = await membershipQuery.ExecuteAsync(
            new HouseholdMembershipRequest(householdId, userId),
            Context.ConnectionAborted);

        if (membership.IsFailure)
        {
            throw new HubException(membership.Error!.Message);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, HouseholdGroup(householdId), Context.ConnectionAborted);
    }

    public Task LeaveHousehold(Guid householdId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, HouseholdGroup(householdId), Context.ConnectionAborted);

    public static string HouseholdGroup(Guid householdId) => $"household:{householdId}";
}
