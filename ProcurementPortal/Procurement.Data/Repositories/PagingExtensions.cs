using Microsoft.EntityFrameworkCore;
using Procurement.Models.DTOs;

namespace Procurement.Data.Repositories;

public static class PagingExtensions
{
    // Runs two SQL statements: COUNT(*) of the filtered query, then one page of it (OFFSET/FETCH).
    // The query must already be ordered. A page past the end gives the last page.
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, PageQuery page)
    {
        var size = page.SafePageSize;
        var total = await query.CountAsync();
        var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        var number = Math.Min(page.SafePage, lastPage);

        var items = total == 0
            ? new List<T>()
            : await query.Skip((number - 1) * size).Take(size).ToListAsync();

        return new PagedResult<T> { Items = items, Page = number, PageSize = size, TotalCount = total };
    }
}
