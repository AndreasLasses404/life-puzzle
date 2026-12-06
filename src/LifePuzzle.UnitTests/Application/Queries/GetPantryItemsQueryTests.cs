using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Queries.GetPantryItems;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Pantry;
using Moq;

namespace LifePuzzle.UnitTests.Application.Queries;

public class GetPantryItemsQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 23, 30, 0, TimeSpan.Zero);

    private readonly Mock<IPantryItemRepository> _repository = new();
    private readonly GetPantryItemsQuery _query;
    private readonly Guid _householdId = Guid.NewGuid();

    public GetPantryItemsQueryTests()
    {
        _query = new GetPantryItemsQuery(_repository.Object, new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task ExecuteAsync_PassesTheCutoffThreeDaysAfterTodaysUtcDate()
    {
        PantryItemFilter? captured = null;
        _repository
            .Setup(r => r.GetPagedAsync(_householdId, It.IsAny<PantryItemFilter>(), 0, 20, It.IsAny<CancellationToken>()))
            .Callback<Guid, PantryItemFilter, int, int, CancellationToken>((_, filter, _, _, _) => captured = filter)
            .ReturnsAsync((Array.Empty<PantryItem>(), 0));

        var result = await _query.ExecuteAsync(
            new GetPantryItemsRequest(_householdId, LowStock: true, ExpiringSoon: true, NeedsAttention: false, "Freezer", new PagedRequest(1, 20)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 12, 9), captured!.ExpiryCutoff);
        Assert.Equal((true, true, false, StoragePlace.Freezer), (captured.LowStock, captured.ExpiringSoon, captured.NeedsAttention, captured.StoragePlace));
    }

    [Theory]
    [InlineData("Garage")]
    [InlineData("freezer")]
    [InlineData("7")]
    public async Task ExecuteAsync_UnknownStoragePlace_ReturnsValidationFailure(string storagePlace)
    {
        var result = await _query.ExecuteAsync(
            new GetPantryItemsRequest(_householdId, false, false, false, storagePlace, new PagedRequest(1, 20)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        _repository.Verify(
            r => r.GetPagedAsync(It.IsAny<Guid>(), It.IsAny<PantryItemFilter>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
