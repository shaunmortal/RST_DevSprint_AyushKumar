using Invigilo.Api.Dtos;

namespace Invigilo.Api.Tests;

public class StudentGroupRequestTests
{
    [Fact]
    public void NameLimits_DoNotCountTheSpacesAroundTheName()
    {
        var longestName = new string('a', StudentGroupLimits.MaxNameLength);

        Assert.Empty(RequestValidation.Errors(new StudentGroupRequest($"  {longestName}  ", [])));
        Assert.Single(RequestValidation.Errors(new StudentGroupRequest("  a  ", [])));
    }

    [Fact]
    public void AGroupOfTheMaximumSize_FitsIntoOneExam()
    {
        int[] studentIds = [.. Enumerable.Range(1, StudentGroupLimits.MaxStudents)];

        Assert.Empty(RequestValidation.Errors(new StudentGroupRequest("BCA Semester 5", studentIds)));
        Assert.Single(RequestValidation.Errors(new StudentGroupRequest("BCA Semester 5", [.. studentIds, 501])));
        Assert.Empty(RequestValidation.Errors(new AssignStudentsRequest(studentIds)));
    }
}
