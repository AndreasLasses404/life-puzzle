using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Application.Mapping;

public static class PagingMapping
{
    public static PagedResponse<TResponse> ToPagedResponse<TEntity, TResponse>(
        this (IReadOnlyList<TEntity> Items, int TotalCount) page,
        PagedRequest request,
        Func<TEntity, TResponse> map) =>
        new(page.Items.Select(map).ToList(), request.NormalizedPage, request.NormalizedPageSize, page.TotalCount);
}
