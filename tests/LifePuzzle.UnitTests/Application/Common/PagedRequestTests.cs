using LifePuzzle.Application.Common;

namespace LifePuzzle.UnitTests.Application.Common;

public class PagedRequestTests
{
    [Fact]
    public void SkipCount_WithHugePage_DoesNotOverflow()
    {
        var request = new PagedRequest(int.MaxValue, PagedRequest.MaxPageSize);

        Assert.True(request.SkipCount >= 0);
    }
}
