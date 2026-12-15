using System.Text;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class QuestionImportTests
{
    private const string Header =
        "Subject,Question,Option A,Option B,Option C,Option D,Correct option,Marks,Difficulty\r\n";

    private static readonly List<Subject> Subjects =
    [
        new() { Id = 1, Name = "Computer Science" },
        new() { Id = 2, Name = "Mathematics" },
    ];

    [Fact]
    public void Parse_TurnsEveryRowIntoAQuestionRequest()
    {
        var csv =
            Header
            + "Computer Science,\"Which keyword, in C#, stops inheritance?\",static,sealed,abstract,readonly,B,2,Easy\r\n"
            + " mathematics ,\"What is 15% of 200?\r\nShow no working.\",15,30,20,25, c ,3, hard \r\n";

        var (questions, problems) = QuestionImportService.Parse(csv, Subjects);

        Assert.Empty(problems);
        Assert.Equal(
            [
                (1, "Which keyword, in C#, stops inheritance?", 2, Difficulty.Easy, 1),
                (2, "What is 15% of 200?\r\nShow no working.", 3, Difficulty.Hard, 2),
            ],
            questions.Select(Summary)
        );
        Assert.Equal(["static", "sealed", "abstract", "readonly"], questions[0].Options);
    }

    [Fact]
    public void Parse_IgnoresBlankRows()
    {
        var csv = Header + "\r\n,,,,,,,,\r\nMathematics,What is 2 + 2?,3,4,5,6,B,1,Easy\r\n , , ,,,,,,\r\n";

        var (questions, problems) = QuestionImportService.Parse(csv, Subjects);

        Assert.Empty(problems);
        Assert.Single(questions);
    }

    [Fact]
    public void Parse_ReportsEveryInvalidRowWithItsLineNumber()
    {
        var csv =
            Header
            + "Mathematics,What is 2 + 2?,3,4,5,6,B,1,Easy\r\n"
            + "Physics,What is 2 + 2?,3,4,5,6,E,two,Expert\r\n"
            + "Mathematics,What is 2 + 2?,3,4\r\n"
            + "Mathematics,\"Two\r\nlines?\",3,3,5,6,A,0,Medium\r\n";

        var (questions, problems) = QuestionImportService.Parse(csv, Subjects);

        Assert.Single(questions);
        Assert.Equal(
            [
                new CsvLineError(3, "Subject \"Physics\" does not exist."),
                new CsvLineError(3, "Correct option must be A, B, C or D."),
                new CsvLineError(3, "Marks must be a whole number."),
                new CsvLineError(3, "Difficulty must be Easy, Medium or Hard."),
                new CsvLineError(4, "Expected 9 columns but found 4."),
                new CsvLineError(5, "The field Marks must be between 1 and 100."),
                new CsvLineError(5, "All four options must be different."),
            ],
            problems
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("Question,Subject,Option A,Option B,Option C,Option D,Correct option,Marks,Difficulty\r\n")]
    [InlineData("Mathematics,What is 2 + 2?,3,4,5,6,B,1,Easy\r\n")]
    public void Parse_ReportsAMissingOrWrongHeaderOnLineOne(string csv)
    {
        var (questions, problems) = QuestionImportService.Parse(csv, Subjects);

        Assert.Empty(questions);
        var problem = Assert.Single(problems);
        Assert.Equal(1, problem.Line);
        Assert.StartsWith("The first row must be the column headings: Subject, Question, Option A", problem.Message);
    }

    [Fact]
    public void Parse_ReportsMalformedCsvWithItsLineNumber()
    {
        var csv = Header + "Mathematics,What is 2 + 2?,3,4,5,6,B,1,Easy\r\nMathematics,\"Unclosed,3,4,5,6,B,1,Easy\r\n";

        var (questions, problems) = QuestionImportService.Parse(csv, Subjects);

        Assert.Empty(questions);
        Assert.Equal([new CsvLineError(3, "A quoted field is not closed.")], problems);
    }

    [Fact]
    public void Parse_Throws_WhenTheFileHasNoQuestions()
    {
        var error = Assert.Throws<ApiException>(() => QuestionImportService.Parse(Header + "\r\n", Subjects));

        Assert.Equal(400, error.StatusCode);
        Assert.Equal("The file has no questions below the column headings.", error.Message);
    }

    [Fact]
    public void Parse_Throws_WhenTheFileHasMoreThan500Questions()
    {
        var csv = new StringBuilder(Header);
        for (var i = 0; i < 501; i++)
        {
            csv.Append("Mathematics,What is 2 + 2?,3,4,5,6,B,1,Easy\r\n");
        }

        var error = Assert.Throws<ApiException>(() => QuestionImportService.Parse(csv.ToString(), Subjects));

        Assert.Equal("A file can contain at most 500 questions; this one has 501.", error.Message);
    }

    [Fact]
    public void Parse_PrefersTheExactSubjectName_WhenNamesDifferOnlyInCase()
    {
        List<Subject> subjects = [new() { Id = 1, Name = "Maths" }, new() { Id = 2, Name = "MATHS" }];
        var csv = Header + "MATHS,What is 2 + 2?,3,4,5,6,B,1,Easy\r\nmaths,What is 2 + 3?,3,4,5,6,C,1,Easy\r\n";

        var (questions, problems) = QuestionImportService.Parse(csv, subjects);

        Assert.Equal([2], questions.Select(q => q.SubjectId));
        Assert.Equal([new CsvLineError(3, "Subject \"maths\" does not exist.")], problems);
    }

    [Fact]
    public void Template_ContainsOnlyTheHeaderRow()
    {
        var bytes = QuestionImportService.Template();

        Assert.Equal(Header, Encoding.UTF8.GetString(bytes[3..]));
    }

    private static (int SubjectId, string Text, int Marks, Difficulty? Difficulty, int Correct) Summary(
        QuestionRequest question
    ) => (question.SubjectId, question.Text, question.Marks, question.Difficulty, question.CorrectOptionIndex);
}
