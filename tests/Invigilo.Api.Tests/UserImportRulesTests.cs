using System.Text;

using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;
using Invigilo.Api.Services;

namespace Invigilo.Api.Tests;

public class UserImportRulesTests
{
    private const string Header = "fullName,email,password,role\r\n";

    [Fact]
    public void Parse_TurnsEveryRowIntoAUserRequest()
    {
        // Arrange: spaces around a cell are trimmed; spaces inside a password belong to it.
        var csv =
            Header
            + " Neha Singh , Neha@Invigilo.test ,pass word, examiner \r\n"
            + "\r\n"
            + "\"Rao, Arjun\",arjun@invigilo.test,Student@123,STUDENT\r\n";

        // Act
        var (rows, problems) = UserImportService.Parse(csv);

        // Assert
        Assert.Empty(problems);
        Assert.Equal(
            [
                new UserImportRow(2, new("Neha Singh", "neha@invigilo.test", "pass word", UserRole.Examiner)),
                new UserImportRow(4, new("Rao, Arjun", "arjun@invigilo.test", "Student@123", UserRole.Student)),
            ],
            rows
        );
    }

    [Theory]
    [InlineData("Neha Singh,neha@invigilo.test,Student@123,")]
    [InlineData("Neha Singh,neha@invigilo.test,Student@123, ")]
    // Excel can leave out the comma before an empty last cell.
    [InlineData("Neha Singh,neha@invigilo.test,Student@123")]
    public void Parse_ReadsAnEmptyRoleAsStudent(string row)
    {
        var (rows, problems) = UserImportService.Parse(Header + row);

        Assert.Empty(problems);
        Assert.Equal(UserRole.Student, Assert.Single(rows).User.Role);
    }

    [Fact]
    public void Parse_RefusesARoleInPlaceOfALeftOutPassword()
    {
        // The password is missing together with its comma, so the role is the third cell.
        var (_, problems) = UserImportService.Parse(Header + "Neha Singh,neha@invigilo.test, examiner");

        Assert.Equal([new CsvLineError(2, "Expected 4 columns but found 3.")], problems);
    }

    [Theory]
    [InlineData("Neha Singh, neha@invigilo.test, Student@123, Student")]
    [InlineData("Neha Singh,neha@invigilo.test,Student@123 ,Student")]
    public void Parse_RefusesSpacesAroundAPassword(string row)
    {
        // Saved as they are, they would lock the user out: nobody sees them in the file.
        var (_, problems) = UserImportService.Parse(Header + row);

        Assert.Equal([new CsvLineError(2, "The password must not start or end with a space.")], problems);
    }

    [Fact]
    public void Parse_ReportsEveryProblemOfEveryRowWithItsLineNumber()
    {
        const string wrongName =
            "The field FullName must be a string with a minimum length of 2 and a maximum length of 120.";
        const string wrongPassword =
            "The field Password must be a string with a minimum length of 8 and a maximum length of 128.";
        const string wrongRole = "Role must be Admin, Examiner or Student.";
        var csv =
            Header
            + "Neha Singh,neha@invigilo.test,Student@123,Student\r\n"
            + "N,not-an-email,short,Teacher\r\n"
            + "Neha Singh,neha@invigilo.test\r\n"
            + "Neha Again,NEHA@invigilo.test,short,2\r\n"
            + ",,,\r\n"
            + ",,,Student\r\n"
            + ",,,Student\r\n";

        var (_, problems) = UserImportService.Parse(csv);

        Assert.Equal(
            [
                new CsvLineError(3, wrongName),
                new CsvLineError(3, "The Email field is not a valid e-mail address."),
                new CsvLineError(3, wrongPassword),
                new CsvLineError(3, wrongRole),
                new CsvLineError(4, "Expected 4 columns but found 2."),
                new CsvLineError(5, wrongPassword),
                new CsvLineError(5, wrongRole),
                new CsvLineError(5, "This email is already on line 2."),
                new CsvLineError(7, "The FullName field is required."),
                new CsvLineError(7, "The Email field is required."),
                new CsvLineError(7, "The Password field is required."),
                new CsvLineError(8, "The FullName field is required."),
                new CsvLineError(8, "The Email field is required."),
                new CsvLineError(8, "The Password field is required."),
            ],
            problems
        );
    }

    [Fact]
    public void Parse_NeverRepeatsAPassword_EvenWhenTheColumnsAreMixedUp()
    {
        // Arrange: the password is in the email column (and looks like an email), then in the role column.
        const string password = "secret@123";
        var csv =
            Header
            + $"Neha Singh,{password},neha@invigilo.test,Student\r\n"
            + $"Arjun Rao,{password},arjun@invigilo.test,Student\r\n"
            + $"Meera Iyer,meera@invigilo.test,Student,{password}\r\n";

        // Act
        var (_, problems) = UserImportService.Parse(csv);

        // Assert
        Assert.Equal([3, 4, 4], problems.Select(problem => problem.Line));
        Assert.DoesNotContain(
            problems,
            problem => problem.Message.Contains(password, StringComparison.OrdinalIgnoreCase)
        );
    }

    [Fact]
    public void Parse_AcceptsAtMost200Users()
    {
        var rows = Enumerable.Range(1, 201).Select(n => $"Student {n},s{n}@invigilo.test,Student@123,\r\n").ToList();

        var (accepted, problems) = UserImportService.Parse(Header + string.Concat(rows.Take(200)));
        var error = Assert.Throws<ApiException>(() => UserImportService.Parse(Header + string.Concat(rows)));

        Assert.Empty(problems);
        Assert.Equal(200, accepted.Count);
        Assert.Equal(400, error.StatusCode);
        Assert.Equal("A file can contain at most 200 users; this one has 201.", error.Message);
    }

    [Fact]
    public void Template_ContainsOnlyTheHeaderRow()
    {
        var bytes = UserImportService.Template();

        Assert.Equal(Header, Encoding.UTF8.GetString(bytes[3..]));
    }
}
