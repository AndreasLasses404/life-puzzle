using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.UnitTests.Domain;

public class MemberTests
{
    [Theory]
    [InlineData("  ")]
    [InlineData("")]
    public void Create_WithBlankName_Throws(string name)
    {
        Assert.Throws<DomainException>(() => Member.Create(Guid.NewGuid(), name));
    }

    [Fact]
    public void Create_WithTooLongName_Throws()
    {
        Assert.Throws<DomainException>(() => Member.Create(Guid.NewGuid(), new string('a', Member.MaxNameLength + 1)));
    }

    [Fact]
    public void Create_TrimsName()
    {
        var householdId = Guid.NewGuid();

        var member = Member.Create(householdId, " Anna ");

        Assert.Equal("Anna", member.Name);
        Assert.Equal(householdId, member.HouseholdId);
    }

    [Fact]
    public void Rename_ChangesName()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");

        member.Rename("Anna B");

        Assert.Equal("Anna B", member.Name);
    }
}
