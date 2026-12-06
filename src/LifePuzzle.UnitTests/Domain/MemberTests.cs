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

public class MemberKindTests
{
    [Fact]
    public void Create_DefaultsToAdult()
    {
        Assert.Equal(MemberKind.Adult, Member.Create(Guid.NewGuid(), "Anna").Kind);
    }

    [Fact]
    public void CreateLinked_DefaultsToAdult()
    {
        var member = Member.CreateLinked(Guid.NewGuid(), "Anna", MemberRole.Member, "uid", "a@example.com");

        Assert.Equal(MemberKind.Adult, member.Kind);
    }

    [Fact]
    public void Create_WithChildKind_IsChild()
    {
        var member = Member.Create(Guid.NewGuid(), "Kid", MemberRole.Member, MemberKind.Child);

        Assert.Equal(MemberKind.Child, member.Kind);
    }

    [Fact]
    public void SetKind_ChangesKindBothWays()
    {
        var member = Member.Create(Guid.NewGuid(), "Kid");

        member.SetKind(MemberKind.Child);
        Assert.Equal(MemberKind.Child, member.Kind);

        member.SetKind(MemberKind.Adult);
        Assert.Equal(MemberKind.Adult, member.Kind);
    }

    [Fact]
    public void SetKind_ChildOnOwner_ThrowsAndKeepsAdult()
    {
        var owner = Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "o@example.com");

        Assert.Throws<DomainException>(() => owner.SetKind(MemberKind.Child));

        Assert.Equal(MemberKind.Adult, owner.Kind);
    }

    [Fact]
    public void SetKind_AdultOnOwner_Succeeds()
    {
        var owner = Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "o@example.com");

        owner.SetKind(MemberKind.Adult);

        Assert.Equal(MemberKind.Adult, owner.Kind);
    }

    [Fact]
    public void Create_OwnerAsChild_Throws()
    {
        Assert.Throws<DomainException>(() => Member.Create(Guid.NewGuid(), "Owner", MemberRole.Owner, MemberKind.Child));
    }

    [Fact]
    public void SetKind_WithUndefinedKind_Throws()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");

        Assert.Throws<DomainException>(() => member.SetKind((MemberKind)99));
    }
}

public class MemberAccountLinkTests
{
    [Fact]
    public void Create_DefaultsToMemberRoleUnlinked()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");

        Assert.Equal(MemberRole.Member, member.Role);
        Assert.False(member.IsLinked);
        Assert.Null(member.UserId);
    }

    [Fact]
    public void CreateLinked_SetsRoleAndLink()
    {
        var member = Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "Owner@Example.com");

        Assert.Equal(MemberRole.Owner, member.Role);
        Assert.Equal("uid", member.UserId);
        Assert.Equal("owner@example.com", member.UserEmail);
    }

    [Fact]
    public void LinkUser_SetsUserAndNormalizedEmail()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");

        member.LinkUser("uid", "First.Last@gmail.com");

        Assert.Equal("uid", member.UserId);
        Assert.Equal("firstlast@gmail.com", member.UserEmail);
        Assert.True(member.IsLinked);
    }

    [Fact]
    public void LinkUser_WhenAlreadyLinked_Throws()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");
        member.LinkUser("uid", "a@example.com");

        Assert.Throws<DomainException>(() => member.LinkUser("other", "b@example.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void LinkUser_WithBlankUserId_Throws(string userId)
    {
        Assert.Throws<DomainException>(() => Member.Create(Guid.NewGuid(), "Anna").LinkUser(userId, "a@example.com"));
    }

    [Fact]
    public void LinkUser_WithTooLongUserId_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Member.Create(Guid.NewGuid(), "Anna").LinkUser(new string('u', Member.MaxUserIdLength + 1), "a@example.com"));
    }

    [Fact]
    public void UnlinkUser_ClearsLink()
    {
        var member = Member.Create(Guid.NewGuid(), "Anna");
        member.LinkUser("uid", "a@example.com");

        member.UnlinkUser();

        Assert.Null(member.UserId);
        Assert.Null(member.UserEmail);
        Assert.False(member.IsLinked);
    }

    [Fact]
    public void UnlinkUser_Owner_Throws()
    {
        var owner = Member.CreateLinked(Guid.NewGuid(), "Owner", MemberRole.Owner, "uid", "o@example.com");

        Assert.Throws<DomainException>(() => owner.UnlinkUser());
    }

    [Fact]
    public void UnlinkUser_NotLinked_Throws()
    {
        Assert.Throws<DomainException>(() => Member.Create(Guid.NewGuid(), "Anna").UnlinkUser());
    }
}
