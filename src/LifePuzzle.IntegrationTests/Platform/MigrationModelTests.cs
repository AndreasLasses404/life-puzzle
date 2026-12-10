using LifePuzzle.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LifePuzzle.IntegrationTests.Platform;

/// <summary>Needs no database: guards against a model change that has no migration.</summary>
public class MigrationModelTests
{
    [Fact]
    public void ModelSnapshot_MatchesTheCurrentModel()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .Options;
        using var context = new AppDbContext(options, TimeProvider.System);

        var snapshotModel = context.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        var snapshot = context.GetService<IModelRuntimeInitializer>().Initialize(snapshotModel);
        var differences = context.GetService<IMigrationsModelDiffer>().GetDifferences(
            snapshot.GetRelationalModel(),
            context.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        Assert.Empty(differences);
    }
}
