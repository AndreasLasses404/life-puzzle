namespace LifePuzzle.Api.Extensions;

public static class LoggingExtensions
{
    /// <summary>
    /// Outside Development, writes console logs as JSON so Cloud Logging keeps their structured fields.
    /// Cloud Logging stamps the time itself, so no timestamp is written. Development keeps plain text.
    /// </summary>
    public static ILoggingBuilder AddEnvironmentConsoleFormat(this ILoggingBuilder logging, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return logging;
        }

        return logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = null;
        });
    }
}
