namespace LifePuzzle.Api.Extensions;

public static class CorsExtensions
{
    public const string FrontendPolicy = "Frontend";

    /// <summary>For the SignalR hubs; see <see cref="AddConfiguredCors"/>.</summary>
    public const string RealtimePolicy = "Realtime";

    /// <summary>
    /// Allows the configured frontend origins (<c>Cors:AllowedOrigins</c>) to call the API with a bearer token.
    /// No origins configured means no cross-origin access. The realtime policy admits the same origins, plus what
    /// the SignalR client needs: its own headers, DELETE to close long polling, and credentials (sent by default).
    /// </summary>
    public static IServiceCollection AddConfiguredCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendPolicy, policy => policy
                .WithOrigins(origins)
                .WithMethods("GET", "POST", "PUT", "DELETE")
                .WithHeaders("Authorization", "Content-Type"));

            options.AddPolicy(RealtimePolicy, policy => policy
                .WithOrigins(origins)
                .WithMethods("GET", "POST", "DELETE")
                .WithHeaders("Authorization", "Content-Type", "X-Requested-With", "X-SignalR-User-Agent")
                .AllowCredentials());
        });

        return services;
    }
}
