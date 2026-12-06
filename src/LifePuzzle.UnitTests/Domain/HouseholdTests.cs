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

    [Fact]
    public void Create_WithoutCurrency_DefaultsToSek()
    {
        Assert.Equal("SEK", Household.Create("Home").Currency);
    }

    [Fact]
    public void Create_WithCurrency_UsesIt()
    {
        Assert.Equal("EUR", Household.Create("Home", "EUR").Currency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("SE")]
    [InlineData("SEKK")]
    [InlineData("sek")]
    [InlineData("Sek")]
    [InlineData("S3K")]
    [InlineData("ÅÄÖ")]
    [InlineData(" SEK")]
    public void Create_WithInvalidCurrency_Throws(string currency)
    {
        Assert.Throws<DomainException>(() => Household.Create("Home", currency));
    }

    [Fact]
    public void ChangeCurrency_ChangesCurrency()
    {
        var household = Household.Create("Home");

        household.ChangeCurrency("NOK");

        Assert.Equal("NOK", household.Currency);
    }

    [Theory]
    [InlineData("nok")]
    [InlineData("NO")]
    [InlineData("NOKK")]
    public void ChangeCurrency_WithInvalidCurrency_ThrowsAndKeepsCurrent(string currency)
    {
        var household = Household.Create("Home", "EUR");

        Assert.Throws<DomainException>(() => household.ChangeCurrency(currency));

        Assert.Equal("EUR", household.Currency);
    }
}
