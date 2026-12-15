using Invigilo.Api.Dtos;
using Invigilo.Api.Services.Csv;

namespace Invigilo.Api.Tests;

public class CsvImportTests
{
    [Fact]
    public void Failed_ListsTheFirst50ProblemsByLine()
    {
        // Arrange: in another order, like the taken emails that are looked up after every row was read.
        var problems = Enumerable.Range(2, 60).Reverse().Select(line => new CsvLineError(line, "Wrong.")).ToList();

        // Act
        var error = CsvImport.Failed(problems);

        // Assert
        Assert.Equal(400, error.StatusCode);
        Assert.Equal("Nothing was imported because the file has 60 problems. The first 50 are listed.", error.Message);
        var listed = Assert.IsType<List<CsvLineError>>(error.Extensions["rowErrors"]);
        Assert.Equal(Enumerable.Range(2, 50), listed.Select(problem => problem.Line));
    }
}
