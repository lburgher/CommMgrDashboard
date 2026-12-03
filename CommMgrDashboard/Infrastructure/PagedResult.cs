using System.Collections;

namespace CommMgrDashboard.Infrastructure;

/// <summary>
/// One page of rows plus the paging numbers. Replaces PagedList's StaticPagedList,
/// which the original app used and which has no .NET 10 version.
/// </summary>
public class PagedResult<T> : IEnumerable<T>
{
    private readonly List<T> _items;

    public PagedResult(IEnumerable<T> items, int pageNumber, int pageSize, int totalItemCount)
    {
        _items = items?.ToList() ?? [];
        PageNumber = pageNumber < 1 ? 1 : pageNumber;
        PageSize = pageSize < 1 ? 1 : pageSize;
        TotalItemCount = totalItemCount < 0 ? 0 : totalItemCount;
        PageCount = TotalItemCount == 0 ? 0 : (int)Math.Ceiling(TotalItemCount / (double)PageSize);
    }

    public int PageNumber { get; }
    public int PageSize { get; }
    public int TotalItemCount { get; }
    public int PageCount { get; }

    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
