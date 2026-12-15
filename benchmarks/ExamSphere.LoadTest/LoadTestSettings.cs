using System.Globalization;

namespace ExamSphere.LoadTest;

/// <summary>
/// Settings from <c>--option value</c> arguments or LOADTEST_* environment variables (arguments win). Nothing secret
/// has a default: pass the admin password as LOADTEST_ADMIN_PASSWORD so it stays out of the process list.
/// </summary>
internal sealed record LoadTestSettings(
    Uri BaseUrl,
    string AdminEmail,
    string AdminPassword,
    int Students,
    int Questions
)
{
    public const string Usage = """
        Usage: dotnet run -c Release -- --base-url <url> --admin-email <email> [--students 50] [--questions 20]
        Each option can also come from an environment variable: LOADTEST_BASE_URL, LOADTEST_ADMIN_EMAIL,
        LOADTEST_ADMIN_PASSWORD (required), LOADTEST_STUDENTS, LOADTEST_QUESTIONS.
        The run creates users and exams: point it at a throwaway database, never at real data.
        Every student logs in from this machine's IP, so start the API with RateLimits__LoginPerMinute raised.
        """;

    private const int DefaultStudents = 50;
    private const int DefaultQuestions = 20;
    // Every student is assigned to one exam, and the API assigns at most 500 students to an exam
    // (ExamLimits.MaxStudents), so a bigger run would fail only after creating all its accounts.
    private const int MaxStudents = 500;
    private const int MaxQuestions = 100;

    /// <summary>The address all API paths are relative to: the base URL plus <c>api/</c>.</summary>
    public Uri ApiUrl => new(BaseUrl, "api/");

    private static readonly Dictionary<string, string> EnvironmentVariables = new()
    {
        ["--base-url"] = "LOADTEST_BASE_URL",
        ["--admin-email"] = "LOADTEST_ADMIN_EMAIL",
        ["--admin-password"] = "LOADTEST_ADMIN_PASSWORD",
        ["--students"] = "LOADTEST_STUDENTS",
        ["--questions"] = "LOADTEST_QUESTIONS",
    };

    /// <exception cref="ArgumentException">An option is unknown, missing or out of range.</exception>
    public static LoadTestSettings Parse(string[] args)
    {
        var options = ReadArguments(args);
        string? Value(string option) =>
            options.GetValueOrDefault(option) ?? Environment.GetEnvironmentVariable(EnvironmentVariables[option]);

        if (
            !Uri.TryCreate(Value("--base-url"), UriKind.Absolute, out var baseUrl)
            || baseUrl.Scheme is not ("http" or "https")
        )
        {
            throw new ArgumentException("Set --base-url (or LOADTEST_BASE_URL) to the API address.");
        }

        return new LoadTestSettings(
            new Uri(baseUrl.GetLeftPart(UriPartial.Authority) + "/"),
            Required(Value("--admin-email"), "--admin-email (or LOADTEST_ADMIN_EMAIL)"),
            Required(Value("--admin-password"), "LOADTEST_ADMIN_PASSWORD (or --admin-password)"),
            Number(Value("--students"), "--students", DefaultStudents, MaxStudents),
            Number(Value("--questions"), "--questions", DefaultQuestions, MaxQuestions)
        );
    }

    private static Dictionary<string, string> ReadArguments(string[] args)
    {
        var options = new Dictionary<string, string>();
        for (var index = 0; index < args.Length; index += 2)
        {
            if (!EnvironmentVariables.ContainsKey(args[index]) || index + 1 >= args.Length)
            {
                throw new ArgumentException($"Unknown option or missing value: {args[index]}");
            }
            options[args[index]] = args[index + 1];
        }
        return options;
    }

    private static string Required(string? value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"Set {name}.") : value;

    private static int Number(string? value, string name, int defaultValue, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }
        var isValid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number);
        return isValid && number >= 1 && number <= max
            ? number
            : throw new ArgumentException($"{name} must be a whole number from 1 to {max}.");
    }

    /// <summary>Leaves the admin password out, unlike the generated record text.</summary>
    public override string ToString() => $"{BaseUrl} as {AdminEmail}, {Students} students, {Questions} questions";
}
