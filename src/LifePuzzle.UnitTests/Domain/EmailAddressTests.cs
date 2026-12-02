using LifePuzzle.Domain.Common;

namespace LifePuzzle.UnitTests.Domain;

public class EmailAddressTests
{
    [Theory]
    [InlineData("First.Last+x@GoogleMail.com")]
    [InlineData(" firstlast@gmail.com ")]
    [InlineData("f.i.r.s.t.l.a.s.t@gmail.com")]
    public void Normalize_GmailVariants_AreEqual(string email)
    {
        Assert.Equal("firstlast@gmail.com", EmailAddress.Normalize(email));
    }

    [Fact]
    public void Normalize_OtherDomains_KeepDotsAndPlus()
    {
        Assert.Equal("a.b+c@example.com", EmailAddress.Normalize("A.B+c@Example.com"));
    }
}
