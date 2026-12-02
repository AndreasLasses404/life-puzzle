using LifePuzzle.Infrastructure.Persistence;
using LifePuzzle.IntegrationTests.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace LifePuzzle.IntegrationTests;

public class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AllowedOrigin = "https://app.example.com";

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("life_puzzle_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    /// <summary>When true (default), the Firebase scheme is replaced by <see cref="TestAuthHandler"/>.</summary>
    protected virtual bool UseTestAuthentication => true;

    /// <summary>A client signed in as <paramref name="user"/>.</summary>
    public HttpClient CreateClientFor(TestUser user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Remove(TestUser.HeaderName);
        client.DefaultRequestHeaders.Add(TestUser.HeaderName, user.ToHeader());
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", _dbContainer.GetConnectionString());
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.UseSetting("Firebase:ProjectId", "test-project");
        builder.UseSetting("Households:CreatorEmails:0", TestUser.Owner.Email);
        builder.UseSetting("Households:CreatorEmails:1", TestUser.Wife.Email);

        if (UseTestAuthentication)
        {
            builder.ConfigureTestServices(services => services
                .AddAuthentication(options =>
                {
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { }));
        }
    }

    /// <summary>Every client is signed in as <see cref="TestUser.Owner"/> unless a test says otherwise.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);

        if (UseTestAuthentication)
        {
            client.DefaultRequestHeaders.Add(TestUser.HeaderName, TestUser.Owner.ToHeader());
        }
    }

    public async Task InitializeAsync()
    {
        await _dbContainer.StartAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await _dbContainer.StopAsync();
        await base.DisposeAsync();
    }
}
