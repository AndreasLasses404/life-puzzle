using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.UnitTests.Domain;

public class GroceryItemOrderingTests
{
    private readonly Guid _listId = Guid.NewGuid();

    [Fact]
    public void Move_WithinCategoryDown_ShiftsTheItemsBetween()
    {
        var group = Group(GroceryCategory.Dairy, "A", "B", "C", "D");

        var result = GroceryItemOrdering.Move(group[0], GroceryCategory.Dairy, 2, group, group);

        Assert.Equal(["B", "C", "A", "D"], Names(result));
        Assert.Equal([0, 1, 2, 3], result.Select(i => i.Position));
    }

    [Fact]
    public void Move_WithinCategoryUp_ShiftsTheItemsBetween()
    {
        var group = Group(GroceryCategory.Dairy, "A", "B", "C", "D");

        var result = GroceryItemOrdering.Move(group[3], GroceryCategory.Dairy, 1, group, group);

        Assert.Equal(["A", "D", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2, 3], result.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToTheSamePlace_ChangesNothing()
    {
        var group = Group(GroceryCategory.Dairy, "A", "B", "C");

        var result = GroceryItemOrdering.Move(group[1], GroceryCategory.Dairy, 1, group, group);

        Assert.Equal(["A", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2], group.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToAnotherCategory_InsertsAtThePositionAndRenumbersBothGroups()
    {
        var dairy = Group(GroceryCategory.Dairy, "A", "B", "C");
        var frozen = Group(GroceryCategory.Frozen, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[1], GroceryCategory.Frozen, 1, frozen, dairy);

        Assert.Equal(["X", "B", "Y", "A", "C"], Names(result));
        Assert.Equal(GroceryCategory.Frozen, dairy[1].Category);
        Assert.Equal([0, 1, 2], new[] { frozen[0], dairy[1], frozen[1] }.Select(i => i.Position));
        Assert.Equal([0, 1], new[] { dairy[0], dairy[2] }.Select(i => i.Position));
    }

    [Fact]
    public void Move_ToAnotherCategory_ClosesTheGapInTheSourceGroup()
    {
        var dairy = Group(GroceryCategory.Dairy, "A", "B", "C");
        var frozen = Group(GroceryCategory.Frozen, "X");

        GroceryItemOrdering.Move(dairy[0], GroceryCategory.Frozen, 0, frozen, dairy);

        Assert.Equal(0, dairy[1].Position);
        Assert.Equal(1, dairy[2].Position);
    }

    [Fact]
    public void Move_PositionPastTheEnd_PutsTheItemLast()
    {
        var dairy = Group(GroceryCategory.Dairy, "A", "B");
        var frozen = Group(GroceryCategory.Frozen, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[0], GroceryCategory.Frozen, 99, frozen, dairy);

        Assert.Equal(["X", "Y", "A", "B"], Names(result));
        Assert.Equal(2, dairy[0].Position);
        Assert.Equal(0, dairy[1].Position);
    }

    [Fact]
    public void Move_PositionPastTheEndWithinCategory_PutsTheItemLast()
    {
        var group = Group(GroceryCategory.Dairy, "A", "B", "C");

        var result = GroceryItemOrdering.Move(group[0], GroceryCategory.Dairy, int.MaxValue, group, group);

        Assert.Equal(["B", "C", "A"], Names(result));
        Assert.Equal(2, group[0].Position);
    }

    [Fact]
    public void Move_IntoAnEmptyCategory_MakesItTheOnlyItemAtPositionZero()
    {
        var dairy = Group(GroceryCategory.Dairy, "A", "B");

        var result = GroceryItemOrdering.Move(dairy[1], GroceryCategory.Frozen, 5, [], dairy);

        Assert.Equal(["B", "A"], Names(result));
        Assert.Equal((GroceryCategory.Frozen, 0), (dairy[1].Category, dairy[1].Position));
        Assert.Equal(0, dairy[0].Position);
    }

    [Fact]
    public void Move_ToUncategorised_UsesTheNullCategoryGroup()
    {
        var dairy = Group(GroceryCategory.Dairy, "A");
        var uncategorised = Group(null, "X", "Y");

        var result = GroceryItemOrdering.Move(dairy[0], null, 1, uncategorised, dairy);

        Assert.Equal(["X", "A", "Y"], Names(result));
        Assert.Null(dairy[0].Category);
        Assert.Equal(1, dairy[0].Position);
    }

    [Fact]
    public void Move_OrdersGroupsWithGapsByPositionBeforeRenumbering()
    {
        var group = new[]
        {
            Item("A", GroceryCategory.Dairy, 7),
            Item("B", GroceryCategory.Dairy, 2),
            Item("C", GroceryCategory.Dairy, 5),
        };

        var result = GroceryItemOrdering.Move(group[0], GroceryCategory.Dairy, 0, group, group);

        Assert.Equal(["A", "B", "C"], Names(result));
        Assert.Equal([0, 1, 2], result.Select(i => i.Position));
    }

    [Fact]
    public void MoveTo_NegativePosition_Throws()
    {
        var item = Item("A", null, 0);

        Assert.Throws<DomainException>(() => item.MoveTo(GroceryCategory.Dairy, -1));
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
