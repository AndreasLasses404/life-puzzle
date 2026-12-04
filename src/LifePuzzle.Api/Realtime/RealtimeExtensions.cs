using LifePuzzle.Api.Extensions;
using LifePuzzle.Application.Realtime;

namespace LifePuzzle.Api.Realtime;

public static class RealtimeExtensions
{
    public const string HubsPath = "/hubs";

    /// <remarks>
    /// Groups live in this process's memory: run a single API instance (Cloud Run max-instances=1),
    /// or add a backplane before scaling out, or members on other instances miss updates.
    /// </remarks>
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddScoped<IGroceryListNotifier, SignalRGroceryListNotifier>();
        return services;
    }

    public static WebApplication MapRealtime(this WebApplication app)
    {
        // Close the connection when the token expires (Firebase: one hour), so a member who has been
        // removed stops receiving updates; the client reconnects with a fresh token.
        app.MapHub<GroceryListHub>(GroceryListHub.Path, options => options.CloseOnAuthenticationExpiration = true)
            .RequireCors(CorsExtensions.RealtimePolicy);

        return app;
    }
}
