using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryItemOrderingTests
{
    private readonly Guid _listId = Guid.NewGuid();
    private readonly GroceryCategory _dairy;
    private readonly GroceryCategory _frozen;

    public GroceryItemOrderingTests()
    {
        _dairy = GroceryCategory.Create(_listId, "Dairy", 0);
        _frozen = GroceryCategory.Create(_listId, "Frozen", 1);
    }

    [Fact]
    public void Move_WithinCategoryDown_ShiftsTheItemsBetween()
    {
        var group = Group(_dairy, "A", "B", "C", "D");

        var result = GroceryItemOrdering.Move(group[0], _dairy, 2, group, group);

        Assert.Equal(["B", "C", "A", "D"], Names(result));
        Assert.Equal([0, 1, 2, 3], result.Select(i => i.Position));
    }

    [Fact]
    public void Move_WithinCategoryUp_ShiftsTheItemsBetween()
    {
        var group = Group(_dairy, "A", "B", "C", "D");

        var result = GroceryItemOrdering.Move(group[3], _dairy, 1, group, group);

        Assert.Equal(["A", "D", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2, 3], result.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToTheSamePlace_ChangesNothing()
    {
        var group = Group(_dairy, "A", "B", "C");

        var result = GroceryItemOrdering.Move(group[1], _dairy, 1, group, group);

        Assert.Equal(["A", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2], group.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToAnotherCategory_InsertsAtThePositionAndRenumbersBothGroups()
    {
        var dairy = Group(_dairy, "A", "B", "C");
        var frozen = Group(_frozen, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[1], _frozen, 1, frozen, dairy);

        Assert.Equal(["X", "B", "Y", "A", "C"], Names(result));
        Assert.Equal(_frozen, dairy[1].Category);
        Assert.Equal(_frozen.Id, dairy[1].CategoryId);
        Assert.Equal([0, 1, 2], new[] { frozen[0], dairy[1], frozen[1] }.Select(i => i.Position));
        Assert.Equal([0, 1], new[] { dairy[0], dairy[2] }.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToAnotherCategory_ClosesTheGapInTheSourceGroup()
    {
        var dairy = Group(_dairy, "A", "B", "C");
        var frozen = Group(_frozen, "X");

        GroceryItemOrdering.Move(dairy[0], _frozen, 0, frozen, dairy);

        Assert.Equal(0, dairy[1].Position);
        Assert.Equal(1, dairy[2].Position);
    }

    [Fact]
    public void Move_PositionPastTheEnd_PutsTheItemLast()
    {
        var dairy = Group(_dairy, "A", "B");
        var frozen = Group(_frozen, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[0], _frozen, 99, frozen, dairy);

        Assert.Equal(["X", "Y", "A", "B"], Names(result));
        Assert.Equal(2, dairy[0].Position);
        Assert.Equal(0, dairy[1].Position);
    }

    [Fact]
    public void Move_PositionPastTheEndWithinCategory_PutsTheItemLast()
    {
        var group = Group(_dairy, "A", "B", "C");

        var result = GroceryItemOrdering.Move(group[0], _dairy, int.MaxValue, group, group);

        Assert.Equal(["B", "C", "A"], Names(result));
        Assert.Equal(2, group[0].Position);
    }

    [Fact]
    public void Move_IntoAnEmptyCategory_MakesItTheOnlyItemAtPositionZero()
    {
        var dairy = Group(_dairy, "A", "B");

        var result = GroceryItemOrdering.Move(dairy[1], _frozen, 5, [], dairy);

        Assert.Equal(["B", "A"], Names(result));
        Assert.Equal((_frozen, 0), (dairy[1].Category, dairy[1].Position));
        Assert.Equal(0, dairy[0].Position);
    }

    [Fact]
    public void Move_ToUncategorised_UsesTheNullCategoryGroup()
    {
        var dairy = Group(_dairy, "A");
        var uncategorised = Group(null, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[0], null, 1, uncategorised, dairy);

        Assert.Equal(["X", "A", "Y"], Names(result));
        Assert.Null(dairy[0].Category);
        Assert.Null(dairy[0].CategoryId);
        Assert.Equal(1, dairy[0].Position);
    }

    [Fact]
    public void Move_OrdersGroupsWithGapsByPositionBeforeRenumbering()
    {
        var group = new[]
        {
            Item("A", _dairy, 7),
            Item("B", _dairy, 2),
            Item("C", _dairy, 5),
        };

        var result = GroceryItemOrdering.Move(group[0], _dairy, 0, group, group);

        Assert.Equal(["A", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2], result.Select(i => i.Position));
    }

    [Fact]
    public void MoveTo_NegativePosition_Throws()
    {
        var item = Item("A", null, 0);

        Assert.Throws<DomainException>(() => item.MoveTo(_dairy, -1));
    }

    [Fact]
    public void MoveTo_CategoryOfAnotherList_Throws()
    {
        var item = Item("A", null, 0);

        Assert.Throws<DomainException>(() => item.MoveTo(GroceryCategory.Create(Guid.NewGuid(), "Dairy", 0), 0));
    }

    [Fact]
    public void Create_DefaultsToPositionZero_AndStoresAGivenPosition()
    {
        Assert.Equal(0, GroceryItem.Create(_listId, "A", null).Position);
        Assert.Equal(4, GroceryItem.Create(_listId, "A", null, position: 4).Position);
    }

    private GroceryItem[] Group(GroceryCategory? category, params string[] names) =>
        names.Select((name, index) => Item(name, category, index)).ToArray();

    private GroceryItem Item(string name, GroceryCategory? category, int position) =>
        GroceryItem.Create(_listId, name, null, category, position: position);

    private static List<string> Names(IEnumerable<GroceryItem> items) => items.Select(i => i.Name).ToList();
}
