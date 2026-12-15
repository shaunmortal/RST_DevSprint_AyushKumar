using System.Buffers;
using System.Text;

namespace ExamSphere.Api.Services.Csv;

/// <summary>
/// Writes CSV files for spreadsheet programs (RFC 4180): fields with commas, quotes or line breaks are quoted,
/// rows end with CRLF, and the bytes are UTF-8 with a byte order mark so Excel detects the encoding.
/// </summary>
public static class CsvWriter
{
    public const string ContentType = "text/csv; charset=utf-8";

    // Spreadsheets run a cell that starts with one of these as a formula (CSV injection),
    // so such a field gets a leading apostrophe and is shown as plain text.
    private static readonly SearchValues<char> FormulaStarts = SearchValues.Create("=+-@\t\r");
    private static readonly SearchValues<char> CharactersToQuote = SearchValues.Create(",\"\r\n");

    /// <summary>The whole file: the header row followed by the data rows.</summary>
    public static byte[] Write(IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var text = new StringBuilder();
        AppendRow(text, header);
        foreach (var row in rows)
        {
            AppendRow(text, row);
        }
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>One field as written to the file: formulas neutralised, quoted when needed. Null is empty.</summary>
    public static string FormatField(string? value)
    {
        var field = value ?? string.Empty;
        if (field.Length > 0 && FormulaStarts.Contains(field[0]))
        {
            field = "'" + field;
        }
        return field.AsSpan().ContainsAny(CharactersToQuote)
            ? $"\"{field.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : field;
    }

    private static void AppendRow(StringBuilder text, IEnumerable<string?> fields) =>
        text.AppendJoin(',', fields.Select(FormatField)).Append("\r\n");
}
