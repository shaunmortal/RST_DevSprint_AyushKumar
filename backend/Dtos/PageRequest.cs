using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Dtos;

/// <summary>
/// The optional ?page= and ?pageSize= of the long lists. With either of them a list answers with that page and the
/// X-Total-Count header; with neither it answers with the whole list, for pickers and CSV exports.
/// </summary>
/// <param name="Page">Page number, from 1. The first page when only pageSize is given.</param>
/// <param name="PageSize">Rows per page, 1 to 200. 50 when only page is given.</param>
public sealed record PageRequest(
    // The upper limit keeps the offset (page times size) inside an int.
    [Range(1, int.MaxValue / PageRequest.MaxPageSize)] int? Page,
    [Range(1, PageRequest.MaxPageSize)] int? PageSize
)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    public static readonly PageRequest WholeList = new(null, null);
}
