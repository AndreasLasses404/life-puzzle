namespace LifePuzzle.Application.Common;

public sealed record PagedRequest(int Page, int PageSize)
{
    public const int MaxPageSize = 100;

    /// <summary>Largest page whose offset still fits in an <see cref="int"/> at <see cref="MaxPageSize"/>.</summary>
    public const int MaxPage = int.MaxValue / MaxPageSize;

    public int SkipCount => (NormalizedPage - 1) * NormalizedPageSize;

    public int NormalizedPage => Math.Clamp(Page, 1, MaxPage);

    public int NormalizedPageSize => PageSize switch
    {
        < 1 => 20,
        > MaxPageSize => MaxPageSize,
        _ => PageSize,
    };
}
