using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LifePuzzle.Infrastructure.Persistence;

/// <summary>
/// Lets EF Core tooling (migrations add/bundle/update) create the context without starting the API host,
/// so tooling needs no API configuration. The migration bundle receives its real connection via <c>--connection</c>.
/// </summary>
public sealed class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Database=life_puzzle";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AppDbContext(options, TimeProvider.System);
    }
}
