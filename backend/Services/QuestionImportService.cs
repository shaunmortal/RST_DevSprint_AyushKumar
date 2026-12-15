using System.Globalization;

using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Security;
using Invigilo.Api.Services.Csv;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>
/// Adds the questions of a CSV file to the examiner's question bank. Every row must pass the same rules as a
/// single question (<see cref="QuestionService.FindProblems"/>); if any row fails, nothing is imported and every
/// problem is reported with its line number.
/// </summary>
public sealed class QuestionImportService(AppDbContext db, TimeProvider clock)
{
    private const int MaxQuestionsPerFile = 500;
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

    /// <summary>A CSV file with only the column headings, to fill in with a spreadsheet program.</summary>
    public static byte[] Template() => CsvWriter.Write(Columns, []);

    /// <summary>Imports all questions of the file in one transaction, or none when any row is invalid.</summary>
    public async Task<CsvImportResponse> ImportAsync(
        IFormFile file,
        CurrentUser examiner,
        CancellationToken cancellationToken
    )
    {
        var text = await CsvImport.ReadTextAsync(file, cancellationToken);
        var subjects = await db.Subjects.AsNoTracking().ToListAsync(cancellationToken);
        var (questions, problems) = Parse(text, subjects);
        if (problems.Count > 0)
        {
            throw CsvImport.Failed(problems);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        db.Questions.AddRange(questions.Select(question => QuestionService.NewQuestion(question, examiner.Id, now)));
        // One SaveChanges call runs in a single transaction: every question is stored, or none is.
        await db.SaveChangesAsync(cancellationToken);
        return new CsvImportResponse(questions.Count);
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
        var (rows, problems) = CsvImport.ReadRows(text, Columns, MaxQuestionsPerFile, "questions");
        var questions = new List<QuestionRequest>();
        foreach (var row in rows)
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
        var difficulty = CsvImport.ParseName<Difficulty>(cells[8]);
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
}
