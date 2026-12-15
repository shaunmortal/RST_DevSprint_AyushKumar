namespace Invigilo.Api.Dtos;

/// <summary>The outcome of a successful CSV import.</summary>
public sealed record CsvImportResponse(int ImportedCount);

/// <summary>A problem found on one line of an imported CSV file (the header row is line 1).</summary>
public sealed record CsvLineError(int Line, string Message);
