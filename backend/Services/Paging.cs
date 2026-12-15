using Invigilo.Api.Dtos;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>The rows of a list. TotalCount is set for a page only: how many rows match the filters in total.</summary>
public sealed record PagedList<T>(List<T> Items, int? TotalCount)
{
    public PagedList<TOutput> ConvertAll<TOutput>(Converter<T, TOutput> converter) =>
        new(Items.ConvertAll(converter), TotalCount);
}

/// <summary>Single place for how the long lists are split into pages.</summary>
public static class Paging
{
    /// <summary>
    /// Loads the requested page, or every row for <see cref="PageRequest.WholeList"/>. Sort the query by a unique key
    /// last: rows that sort equal have no fixed order in SQL, so one could show up on two pages and another on none.
    /// </summary>
    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> rows,
        PageRequest paging,
        CancellationToken cancellationToken
    )
    {
        if (paging == PageRequest.WholeList)
        {
            return new PagedList<T>(await rows.ToListAsync(cancellationToken), TotalCount: null);
        }

        var page = paging.Page ?? 1;
        var pageSize = paging.PageSize ?? PageRequest.DefaultPageSize;
        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await rows.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedList<T>(items, totalCount);
    }
}
