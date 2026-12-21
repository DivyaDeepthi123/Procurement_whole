namespace Procurement.Models.DTOs;

// Which page of a list to return. Page starts at 1; PageSize is kept between 1 and MaxPageSize.
public record PageQuery(int Page = 1, int PageSize = PageQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public int SafePage => Page < 1 ? 1 : Page;
    public int SafePageSize => PageSize < 1 ? DefaultPageSize : Math.Min(PageSize, MaxPageSize);
    public int Skip => (SafePage - 1) * SafePageSize;
}

// One page of a list, read from the database with the filters already applied, plus the total number of matches.
public class PagedResult<T>
{
    public List<T> Items { get; init; } = new();
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = PageQuery.DefaultPageSize;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    // The same page with every item converted (entity -> DTO).
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new()
    {
        Items = Items.Select(map).ToList(),
        Page = Page,
        PageSize = PageSize,
        TotalCount = TotalCount
    };
}
