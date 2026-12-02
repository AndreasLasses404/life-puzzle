using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Invitations;

namespace LifePuzzle.UnitTests.Domain;

public class InvitationTests
{
    [Fact]
    public void Create_NormalizesEmailAndKeepsOriginal()
    {
        var invitation = Invitation.Create(Guid.NewGuid(), " First.Last@gmail.com ", null, "inviter");

        Assert.Equal("First.Last@gmail.com", invitation.Email);
        Assert.Equal("firstlast@gmail.com", invitation.NormalizedEmail);
        Assert.Equal("inviter", invitation.InvitedByUserId);
    }

    [Fact]
    public void IsFor_MatchesGmailVariant()
    {
        var invitation = Invitation.Create(Guid.NewGuid(), "First.Last@gmail.com", null, "inviter");

        Assert.True(invitation.IsFor("firstlast@googlemail.com"));
        Assert.False(invitation.IsFor("someone@gmail.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankEmail_Throws(string email)
    {
        Assert.Throws<DomainException>(() => Invitation.Create(Guid.NewGuid(), email, null, "inviter"));
    }

    [Fact]
    public void Create_WithTooLongEmail_Throws()
    {
        var email = new string('a', Invitation.MaxEmailLength) + "@example.com";

        Assert.Throws<DomainException>(() => Invitation.Create(Guid.NewGuid(), email, null, "inviter"));
    }
}
