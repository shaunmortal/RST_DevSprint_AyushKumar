using System.Text;

using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;

namespace Invigilo.Api.Services.Csv;

/// <summary>
/// The steps every CSV import shares: reading the uploaded file, checking its column headings and number of rows,
/// and refusing it with the problems listed by line. What the cells of a row mean is up to each import.
/// </summary>
public static class CsvImport
{
    /// <summary>The largest upload accepted (1 MB), for [RequestSizeLimit].</summary>
    public const long MaxBytes = 1024 * 1024;

    private const int MaxListedProblems = 50;

    // Invalid bytes throw instead of turning into replacement characters. Because this encoding has a
    // preamble, StreamReader skips a byte order mark at the start of the file and keeps the strict decoder.
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: true,
        throwOnInvalidBytes: true
    );

    /// <summary>The text of an uploaded .csv file. Another kind of file or encoding throws a 400.</summary>
    public static async Task<string> ReadTextAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw ApiException.BadRequest("Only .csv files can be imported.");
        }

        using var reader = new StreamReader(
            file.OpenReadStream(),
            StrictUtf8,
            detectEncodingFromByteOrderMarks: false
        );
        try
        {
            return await reader.ReadToEndAsync(cancellationToken);
        }
        catch (DecoderFallbackException)
        {
            throw ApiException.BadRequest("The file is not UTF-8 text. In Excel, save it as \"CSV UTF-8\".");
        }
    }

    /// <summary>
    /// The rows below the column headings, without the blank ones. Malformed CSV or other headings are returned as a
    /// problem with its line number; a file without rows or with more than <paramref name="maxRows"/> throws a 400.
    /// </summary>
    /// <param name="text">The whole file.</param>
    /// <param name="columns">The column headings, in order.</param>
    /// <param name="maxRows">The most rows one file may have.</param>
    /// <param name="items">What the rows are, as the messages name them, for example "questions".</param>
    public static (List<CsvRow> Rows, List<CsvLineError> Problems) ReadRows(
        string text,
        IReadOnlyList<string> columns,
        int maxRows,
        string items
    )
    {
        List<CsvRow> rows;
        try
        {
            rows = CsvReader.Read(text);
        }
        catch (CsvFormatException error)
        {
            return ([], [new CsvLineError(error.Line, error.Message)]);
        }

        if (rows.Count == 0 || !IsHeader(rows[0], columns))
        {
            var problem = $"The first row must be the column headings: {string.Join(", ", columns)}.";
            return ([], [new CsvLineError(rows.FirstOrDefault()?.Line ?? 1, problem)]);
        }

        var dataRows = rows.Skip(1).Where(row => !row.Fields.All(string.IsNullOrWhiteSpace)).ToList();
        if (dataRows.Count == 0)
        {
            throw ApiException.BadRequest($"The file has no {items} below the column headings.");
        }
        if (dataRows.Count > maxRows)
        {
            throw ApiException.BadRequest(
                $"A file can contain at most {maxRows} {items}; this one has {dataRows.Count}."
            );
        }
        return (dataRows, []);
    }

    /// <summary>The enum value with this name in any letter case, or null. Numbers are not accepted.</summary>
    public static T? ParseName<T>(string text)
        where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (value.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }
        return null;
    }

    /// <summary>
    /// A 400 whose ProblemDetails lists the problems (at most 50, by line) as rowErrors: [{ line, message }].
    /// </summary>
    public static ApiException Failed(IReadOnlyCollection<CsvLineError> problems)
    {
        var listed = problems.OrderBy(problem => problem.Line).Take(MaxListedProblems).ToList();
        var count = problems.Count == 1 ? "1 problem" : $"{problems.Count} problems";
        var detail =
            listed.Count < problems.Count
                ? $"Nothing was imported because the file has {count}. The first {listed.Count} are listed."
                : $"Nothing was imported because the file has {count}. Correct the file and upload it again.";
        return ApiException.BadRequest(detail, new Dictionary<string, object?> { ["rowErrors"] = listed });
    }

    private static bool IsHeader(CsvRow row, IReadOnlyList<string> columns) =>
        row.Fields.Select(field => field.Trim()).SequenceEqual(columns, StringComparer.OrdinalIgnoreCase);
}
