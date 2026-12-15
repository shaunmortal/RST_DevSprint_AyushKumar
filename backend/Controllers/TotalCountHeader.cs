using System.Globalization;

using Invigilo.Api.Services;

namespace Invigilo.Api.Controllers;

/// <summary>
/// The total of a paged list travels in a header, so the body stays a plain array with and without paging.
/// </summary>
public static class TotalCountHeader
{
    public const string Name = "X-Total-Count";

    /// <summary>The rows as the response body; for a page, also sets the header.</summary>
    public static List<T> WithTotalCount<T>(this HttpResponse response, PagedList<T> list)
    {
        if (list.TotalCount is { } totalCount)
        {
            response.Headers[Name] = totalCount.ToString(CultureInfo.InvariantCulture);
        }
        return list.Items;
    }
}
