using LifePuzzle.Api.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace LifePuzzle.IntegrationTests.Logging;

public class LoggingExtensionsTests
{
    [Fact]
    public void AddEnvironmentConsoleFormat_Production_UsesJsonFormatterWithScopes()
    {
        using var provider = BuildLogging(Environments.Production);

        Assert.Equal(ConsoleFormatterNames.Json, provider.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value.FormatterName);
        var json = provider.GetRequiredService<IOptions<JsonConsoleFormatterOptions>>().Value;
        Assert.True(json.IncludeScopes);
        Assert.Null(json.TimestampFormat);
    }

    [Fact]
    public void AddEnvironmentConsoleFormat_Development_KeepsDefaultFormatter()
    {
        using var provider = BuildLogging(Environments.Development);

        Assert.NotEqual(ConsoleFormatterNames.Json, provider.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value.FormatterName);
    }

    private static ServiceProvider BuildLogging(string environmentName) =>
        new ServiceCollection()
            .AddLogging(logging => logging.AddEnvironmentConsoleFormat(new StubHostEnvironment(environmentName)))
            .BuildServiceProvider();

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "LifePuzzle.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
