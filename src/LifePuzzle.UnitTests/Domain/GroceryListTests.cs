using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryListTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => GroceryList.Create(Guid.NewGuid(), name));
    }

    [Fact]
    public void Create_WithTooLongName_Throws()
    {
        Assert.Throws<DomainException>(() =>
            GroceryList.Create(Guid.NewGuid(), new string('a', GroceryList.MaxNameLength + 1)));
    }

    [Fact]
    public void Create_HasNoShopper()
    {
        Assert.Null(GroceryList.Create(Guid.NewGuid(), "Weekly").ShopperMemberId);
    }

    [Fact]
    public void SetShopper_SetsAndClears()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var memberId = Guid.NewGuid();

        list.SetShopper(memberId);
        Assert.Equal(memberId, list.ShopperMemberId);

        list.SetShopper(null);
        Assert.Null(list.ShopperMemberId);
    }

    [Fact]
    public void Rename_LeavesShopperUnchanged()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var memberId = Guid.NewGuid();
        list.SetShopper(memberId);

        list.Rename("Party");

        Assert.Equal(memberId, list.ShopperMemberId);
    }

    [Fact]
    public void Create_IsActiveWithNoCompletion()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");

        Assert.Equal(GroceryListStatus.Active, list.Status);
        Assert.False(list.IsDone);
        Assert.Null(list.CompletedAtUtc);
        Assert.Null(list.CompletedByMemberId);
    }

    [Fact]
    public void MarkDone_RecordsTimeAndMember()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var memberId = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 8, 10, 30, 0, TimeSpan.Zero);

        list.MarkDone(memberId, at);

        Assert.Equal(GroceryListStatus.Done, list.Status);
        Assert.True(list.IsDone);
        Assert.Equal(at, list.CompletedAtUtc);
        Assert.Equal(memberId, list.CompletedByMemberId);
    }

    [Fact]
    public void MarkDone_TruncatesTimeToMicroseconds()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var at = new DateTimeOffset(2026, 12, 8, 10, 30, 0, TimeSpan.Zero).AddTicks(1239);

        list.MarkDone(Guid.NewGuid(), at);

        Assert.Equal(at.AddTicks(-9), list.CompletedAtUtc);
    }

    [Fact]
    public void MarkDone_ClearsShopper()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        list.SetShopper(Guid.NewGuid());

        list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Null(list.ShopperMemberId);
    }

    [Fact]
    public void MarkDone_WhenAlreadyDone_KeepsOriginalCompletion()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var first = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 8, 10, 30, 0, TimeSpan.Zero);
        list.MarkDone(first, at);

        list.MarkDone(Guid.NewGuid(), at.AddHours(2));

        Assert.Equal(first, list.CompletedByMemberId);
        Assert.Equal(at, list.CompletedAtUtc);
    }

    [Fact]
    public void Reopen_ClearsCompletionAndKeepsShopperNull()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        list.SetShopper(Guid.NewGuid());
        list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        list.Reopen();

        Assert.Equal(GroceryListStatus.Active, list.Status);
        Assert.Null(list.CompletedAtUtc);
        Assert.Null(list.CompletedByMemberId);
        Assert.Null(list.ShopperMemberId);
    }

    [Fact]
    public void Reopen_WhenActive_ChangesNothing()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        var shopper = Guid.NewGuid();
        list.SetShopper(shopper);

        list.Reopen();

        Assert.Equal(GroceryListStatus.Active, list.Status);
        Assert.Equal(shopper, list.ShopperMemberId);
    }

    [Fact]
    public void Rename_WhenDone_IsAllowed()
    {
        var list = GroceryList.Create(Guid.NewGuid(), "Weekly");
        list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        list.Rename("Party");

        Assert.Equal("Party", list.Name);
        Assert.True(list.IsDone);
    }

    [Fact]
    public void Rename_TrimsName()
    {
        var householdId = Guid.NewGuid();
        var list = GroceryList.Create(householdId, "Weekly");

        list.Rename("  Party  ");

        Assert.Equal("Party", list.Name);
        Assert.Equal(householdId, list.HouseholdId);
    }
}
