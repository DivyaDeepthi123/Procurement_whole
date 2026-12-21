using Procurement.Models.DTOs;

namespace Procurement.Web.ViewModels;

// One page of a list: either a page the service already read from the database (From), or a page cut
// here from a whole list returned by a service that has no paged version (the constructor).
public class PagedList<T>
{
    public const int DefaultPageSize = 10;

    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstItem => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItem => Math.Min(Page * PageSize, TotalCount);

    public PagedList(IEnumerable<T> source, int page, int pageSize = DefaultPageSize)
    {
        var all = source as IReadOnlyCollection<T> ?? source.ToList();
        PageSize = pageSize < 1 ? DefaultPageSize : pageSize;
        TotalCount = all.Count;
        Page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize)));
        Items = all.Skip((Page - 1) * PageSize).Take(PageSize).ToList();
    }

    private PagedList(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    // A page that was filtered, counted and cut in the database.
    public static PagedList<T> From(PagedResult<T> result) =>
        new(result.Items, result.Page, result.PageSize, result.TotalCount);
}

// Model of the _Pager partial: the page plus the query values to keep in the page links (search, filters).
public record PagerModel(
    int Page,
    int TotalPages,
    int FirstItem,
    int LastItem,
    int TotalCount,
    string Action,
    IDictionary<string, string> RouteValues
)
{
    public static PagerModel For<T>(PagedList<T> list, string action, object? filters = null)
    {
        var values = new Dictionary<string, string>();
        if (filters is not null)
            foreach (var p in filters.GetType().GetProperties())
            {
                var value = p.GetValue(filters);
                var text = value switch
                {
                    null => null,
                    DateTime d => d.ToString("yyyy-MM-dd"),
                    bool b => b ? "true" : "false",
                    _ => value.ToString(),
                };
                if (!string.IsNullOrEmpty(text))
                    values[p.Name] = text;
            }
        return new PagerModel(
            list.Page,
            list.TotalPages,
            list.FirstItem,
            list.LastItem,
            list.TotalCount,
            action,
            values
        );
    }
}
