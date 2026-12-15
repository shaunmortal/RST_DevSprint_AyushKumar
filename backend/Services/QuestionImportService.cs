using System.Globalization;
using System.Text;

using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services.Csv;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Adds the questions of a CSV file to the examiner's question bank. Every row must pass the same rules as a
/// single question (<see cref="QuestionService.FindProblems"/>); if any row fails, nothing is imported and every
/// problem is reported with its line number.
/// </summary>
public sealed class QuestionImportService(AppDbContext db, TimeProvider clock)
{
    private const int MaxQuestionsPerFile = 500;
    private const int MaxListedProblems = 50;
    private const string OptionLetters = "ABCD";

    private static readonly string[] Columns =
    [
        "Subject",
        "Question",
        "Option A",
        "Option B",
        "Option C",
        "Option D",
        "Correct option",
        "Marks",
        "Difficulty",
    ];

    private static readonly string HeaderProblem =
        $"The first row must be the column headings: {string.Join(", ", Columns)}.";

    // Invalid bytes throw instead of turning into replacement characters. Because this encoding has a
    // preamble, StreamReader skips a byte order mark at the start of the file and keeps the strict decoder.
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: true,
        throwOnInvalidBytes: true
    );

    /// <summary>A CSV file with only the column headings, to fill in with a spreadsheet program.</summary>
    public static byte[] Template() => CsvWriter.Write(Columns, []);

    /// <summary>Imports all questions of the file in one transaction, or none when any row is invalid.</summary>
    public async Task<QuestionImportResponse> ImportAsync(
        IFormFile file,
        CurrentUser examiner,
        CancellationToken cancellationToken
    )
    {
        var text = await ReadTextAsync(file, cancellationToken);
        var subjects = await db.Subjects.AsNoTracking().ToListAsync(cancellationToken);
        var (questions, problems) = Parse(text, subjects);
        if (problems.Count > 0)
        {
            throw ImportFailed(problems);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        db.Questions.AddRange(questions.Select(question => QuestionService.NewQuestion(question, examiner.Id, now)));
        // One SaveChanges call runs in a single transaction: every question is stored, or none is.
        await db.SaveChangesAsync(cancellationToken);
        return new QuestionImportResponse(questions.Count);
    }

    /// <summary>
    /// The questions of a CSV text: the column headings first, then one question per row (blank rows are ignored).
    /// Problems are returned with their line numbers; a file without questions or with too many throws a 400.
    /// </summary>
    public static (List<QuestionRequest> Questions, List<CsvLineError> Problems) Parse(
        string text,
        IReadOnlyList<Subject> subjects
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

        if (rows.Count == 0 || !IsHeader(rows[0]))
        {
            return ([], [new CsvLineError(rows.FirstOrDefault()?.Line ?? 1, HeaderProblem)]);
        }

        var dataRows = rows.Skip(1).Where(row => !row.Fields.All(string.IsNullOrWhiteSpace)).ToList();
        if (dataRows.Count == 0)
        {
            throw ApiException.BadRequest("The file has no questions below the column headings.");
        }
        if (dataRows.Count > MaxQuestionsPerFile)
        {
            throw ApiException.BadRequest(
                $"A file can contain at most {MaxQuestionsPerFile} questions; this one has {dataRows.Count}."
            );
        }

        var questions = new List<QuestionRequest>();
        var problems = new List<CsvLineError>();
        foreach (var row in dataRows)
        {
            var (question, rowProblems) = ToQuestion(row.Fields, subjects);
            if (question is not null)
            {
                questions.Add(question);
            }
            problems.AddRange(rowProblems.Select(problem => new CsvLineError(row.Line, problem)));
        }
        return (questions, problems);
    }

    private static bool IsHeader(CsvRow row) =>
        row.Fields.Select(field => field.Trim()).SequenceEqual(Columns, StringComparer.OrdinalIgnoreCase);

    /// <summary>Maps one row to a request and checks it. The request is null when the row has problems.</summary>
    private static (QuestionRequest? Question, List<string> Problems) ToQuestion(
        IReadOnlyList<string> fields,
        IReadOnlyList<Subject> subjects
    )
    {
        if (fields.Count != Columns.Length)
        {
            return (null, [$"Expected {Columns.Length} columns but found {fields.Count}."]);
        }

        var cells = fields.Select(field => field.Trim()).ToArray();
        var subject = FindSubject(subjects, cells[0]);
        var correctIndex = cells[6].Length == 1 ? OptionLetters.IndexOf(char.ToUpperInvariant(cells[6][0])) : -1;
        var difficulty = ParseDifficulty(cells[8]);
        List<string> problems = [];
        if (subject is null)
        {
            problems.Add(cells[0].Length == 0 ? "Subject is required." : $"Subject \"{cells[0]}\" does not exist.");
        }
        if (correctIndex < 0)
        {
            problems.Add("Correct option must be A, B, C or D.");
        }
        if (!int.TryParse(cells[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out var marks))
        {
            problems.Add("Marks must be a whole number.");
        }
        if (difficulty is null)
        {
            problems.Add("Difficulty must be Easy, Medium or Hard.");
        }
        if (problems.Count > 0 || subject is null)
        {
            return (null, problems);
        }

        var question = new QuestionRequest(subject.Id, cells[1], marks, difficulty, cells[2..6], correctIndex);
        problems = QuestionService.FindProblems(question);
        return (problems.Count == 0 ? question : null, problems);
    }

    /// <summary>The subject with exactly this name, otherwise the only one whose name matches ignoring case.</summary>
    private static Subject? FindSubject(IReadOnlyList<Subject> subjects, string name)
    {
        var matches = subjects.Where(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count == 1 ? matches[0] : matches.Find(s => s.Name == name);
    }

    /// <summary>Easy, Medium or Hard in any letter case. Numbers are not accepted.</summary>
    private static Difficulty? ParseDifficulty(string text)
    {
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            if (difficulty.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))
            {
                return difficulty;
            }
        }
        return null;
    }

    private static async Task<string> ReadTextAsync(IFormFile file, CancellationToken cancellationToken)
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

    /// <summary>A 400 whose ProblemDetails lists the problems (at most 50) as rowErrors: [{ line, message }].</summary>
    private static ApiException ImportFailed(List<CsvLineError> problems)
    {
        var listed = problems.Take(MaxListedProblems).ToList();
        var count = problems.Count == 1 ? "1 problem" : $"{problems.Count} problems";
        var detail =
            listed.Count < problems.Count
                ? $"Nothing was imported because the file has {count}. The first {listed.Count} are listed."
                : $"Nothing was imported because the file has {count}. Correct the file and upload it again.";
        return ApiException.BadRequest(detail, new Dictionary<string, object?> { ["rowErrors"] = listed });
    }
}
