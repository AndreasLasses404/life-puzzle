namespace LifePuzzle.Application.Common;

public sealed record PagedRequest(int Page, int PageSize)
{
    public const int MaxPageSize = 100;

    public int SkipCount => (NormalizedPage - 1) * NormalizedPageSize;

    public int NormalizedPage => Page < 1 ? 1 : Page;

    public int NormalizedPageSize => PageSize switch
    {
        < 1 => 20,
        > MaxPageSize => MaxPageSize,
        _ => PageSize,
    };
}
