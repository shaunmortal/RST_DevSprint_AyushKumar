using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Services.Csv;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>One user of an import file and the line of the file they are on.</summary>
public sealed record UserImportRow(int Line, CreateUserRequest User);

/// <summary>
/// Creates an account for every row of a CSV file. Every row must pass the same rules as a single new user (the
/// attributes of <see cref="CreateUserRequest"/>) and have an email nobody else has; if any row fails, nothing is
/// imported and every problem is reported with its line number. A problem never repeats what is in the row: when the
/// columns are mixed up, any cell can hold the password.
/// </summary>
public sealed class UserImportService(AppDbContext db, IPasswordHasher<User> passwordHasher, TimeProvider clock)
{
    private const int MaxUsersPerFile = 200;

    private static readonly string[] Columns = ["fullName", "email", "password", "role"];

    // Half of the cores: the other half keeps answering students who are in an exam during an import.
    private static readonly int HashingThreads = Math.Max(1, Environment.ProcessorCount / 2);

    /// <summary>A CSV file with only the column headings, to fill in with a spreadsheet program.</summary>
    public static byte[] Template() => CsvWriter.Write(Columns, []);

    /// <summary>Creates all users of the file in one transaction, or none when any row is invalid.</summary>
    public async Task<CsvImportResponse> ImportAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var text = await CsvImport.ReadTextAsync(file, cancellationToken);
        var (rows, rowProblems) = Parse(text);
        List<CsvLineError> problems = [.. rowProblems, .. await FindTakenEmailsAsync(rows, cancellationToken)];
        if (problems.Count > 0)
        {
            throw CsvImport.Failed(problems);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        // Hashing a password is slow on purpose, so it waits until every row is valid and then runs in parallel.
        var users = rows.AsParallel()
            .WithDegreeOfParallelism(HashingThreads)
            .WithCancellation(cancellationToken)
            .Select(row => UserService.NewUser(row.User, passwordHasher, now))
            .ToList();

        db.Users.AddRange(users);
        // One SaveChanges call runs in a single transaction. If another request took one of the emails since the check,
        // the unique index refuses the whole import and ApiExceptionHandler answers 409.
        await db.SaveChangesAsync(cancellationToken);
        return new CsvImportResponse(users.Count);
    }

    /// <summary>
    /// The users of a CSV text: the column headings first, then one user per row (blank rows are ignored). Use the
    /// rows only when there are no problems: a row with a problem is returned too, so its email is still checked.
    /// A file without users or with too many throws a 400.
    /// </summary>
    public static (List<UserImportRow> Rows, List<CsvLineError> Problems) Parse(string text)
    {
        var (csvRows, problems) = CsvImport.ReadRows(text, Columns, MaxUsersPerFile, "users");
        var rows = new List<UserImportRow>();
        var lineByEmail = new Dictionary<string, int>();
        foreach (var (line, fields) in csvRows)
        {
            // Excel can leave out the comma before an empty last cell, so a row may end after the password. If it ends
            // with a role, the password is what is missing, and the role must not become the password.
            var endsAfterPassword =
                fields.Count == Columns.Length - 1 && CsvImport.ParseName<UserRole>(fields[2].Trim()) is null;
            if (fields.Count != Columns.Length && !endsAfterPassword)
            {
                problems.Add(new CsvLineError(line, $"Expected {Columns.Length} columns but found {fields.Count}."));
                continue;
            }

            var user = ToUser(fields);
            rows.Add(new UserImportRow(line, user));
            problems.AddRange(RequestValidation.Errors(user).Select(problem => new CsvLineError(line, problem)));
            if (user.Password != user.Password.Trim())
            {
                // Nearly always the space typed after a comma. Saved as it is, it would lock the user out.
                problems.Add(new CsvLineError(line, "The password must not start or end with a space."));
            }
            if (user.Email.Length > 0 && !lineByEmail.TryAdd(user.Email, line))
            {
                problems.Add(new CsvLineError(line, $"This email is already on line {lineByEmail[user.Email]}."));
            }
        }
        return (rows, problems);
    }

    /// <summary>Maps one row to a request. An unknown role becomes null, which the request's rules refuse.</summary>
    private static CreateUserRequest ToUser(IReadOnlyList<string> fields)
    {
        var role = fields.Count == Columns.Length ? fields[3].Trim() : string.Empty;
        return new CreateUserRequest(
            fields[0].Trim(),
            UserService.NormalizeEmail(fields[1]),
            // Not trimmed: Parse refuses spaces around a password instead of changing it without telling the admin.
            fields[2],
            role.Length == 0 ? UserRole.Student : CsvImport.ParseName<UserRole>(role)
        );
    }

    private async Task<IEnumerable<CsvLineError>> FindTakenEmailsAsync(
        List<UserImportRow> rows,
        CancellationToken cancellationToken
    )
    {
        var emails = rows.Select(row => row.User.Email).ToList();
        var taken = await db
            .Users.Where(u => emails.Contains(u.Email))
            .Select(u => u.Email)
            .ToHashSetAsync(cancellationToken);
        return rows.Where(row => taken.Contains(row.User.Email))
            .Select(row => new CsvLineError(row.Line, "Another user already uses this email."));
    }
}
