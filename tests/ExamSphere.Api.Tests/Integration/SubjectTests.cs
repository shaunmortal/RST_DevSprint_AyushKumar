using System.Net;
using System.Net.Http.Json;

using ExamSphere.Api.Dtos;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class SubjectTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task CreatingASubject_Returns201_WithoutALocationToARouteThatDoesNotExist()
    {
        // Arrange
        var examiner = await ExaminerAsync();

        // Act
        using var response = await examiner.Client.PostAsJsonAsync(
            "api/subjects",
            new SubjectRequest($"Subject {Guid.NewGuid():N}", null)
        );

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }
}
