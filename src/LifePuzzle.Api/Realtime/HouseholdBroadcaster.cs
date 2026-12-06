using Microsoft.AspNetCore.SignalR;

namespace LifePuzzle.Api.Realtime;

/// <summary>
/// Sends one event to a household's group on <see cref="HouseholdHub"/>. A failed send is logged, not
/// thrown: the change is already saved and clients catch up by refetching on reconnect.
/// </summary>
public sealed class HouseholdBroadcaster(
    IHubContext<HouseholdHub, IHouseholdClient> hubContext,
    ILogger<HouseholdBroadcaster> logger)
{
    public async Task SendAsync(Guid householdId, string eventName, Func<IHouseholdClient, Task> send)
    {
        try
        {
            await send(hubContext.Clients.Group(HouseholdHub.HouseholdGroup(householdId)));
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not send {EventName} to household {HouseholdId}", eventName, householdId);
        }
    }
}
