using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Households;

namespace LifePuzzle.UnitTests.Domain;

public class HouseholdTests
{
    [Theory]
    [InlineData("  ")]
    [InlineData("")]
    public void Create_WithBlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => Household.Create(name));
    }

    [Fact]
    public void Create_WithTooLongName_Throws()
    {
        Assert.Throws<DomainException>(() => Household.Create(new string('a', Household.MaxNameLength + 1)));
    }

    [Fact]
    public void Rename_ChangesTrimmedName()
    {
        var household = Household.Create("Home");

        household.Rename(" Cabin ");

        Assert.Equal("Cabin", household.Name);
    }
}
