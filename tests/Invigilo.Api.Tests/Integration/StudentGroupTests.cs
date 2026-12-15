using System.Net;
using System.Net.Http.Json;

using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class StudentGroupTests(ApiFactory api) : IntegrationTest(api)
{
    private const string GroupsPath = "api/student-groups";

    [DatabaseFact]
    public async Task Admin_CanCreateRenameAndDeleteAGroup()
    {
        // Arrange
        var admin = await AdminAsync();
        var first = await StudentAsync(1);
        var second = await StudentAsync(2);
        var name = NewName();
        var newName = NewName();

        // Act: create with spaces around the name and one student sent twice, then rename and change the members.
        using var createResponse = await admin.Client.PostAsJsonAsync(
            GroupsPath,
            new StudentGroupRequest($"  {name} ", [first.Id, first.Id])
        );
        var created = await createResponse.Content.ReadFromJsonAsync<StudentGroupDto>(ApiJson.Options);
        var renamed = await UpdateAsync(admin, created!.Id, newName, second.Id);
        var listed = await FindAsync(admin, created.Id);
        using var deleteResponse = await admin.Client.DeleteAsync($"{GroupsPath}/{created.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal(name, created.Name);
        Assert.Equal([first.Id], created.StudentIds);
        Assert.Equal(newName, renamed.Name);
        Assert.Equal([second.Id], renamed.StudentIds);
        Assert.Equal(newName, listed!.Name);
        Assert.Equal([second.Id], listed.StudentIds);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Null(await FindAsync(admin, created.Id));
    }

    [DatabaseFact]
    public async Task DeletingAGroup_KeepsItsStudentsAndTheirExams()
    {
        // Arrange: the same student is in a group and assigned to an exam.
        var admin = await AdminAsync();
        var student = await NewUserAsync(UserRole.Student);
        var group = await CreateAsync(admin, NewName(), student.Id);
        var exam = await CreateExamAsync([student]);

        // Act
        using var response = await admin.Client.DeleteAsync($"{GroupsPath}/{group.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var user = await admin.Client.GetAsync($"api/users/{student.Id}").ReadAsync<UserDto>();
        Assert.True(user.IsActive);
        var detail = await admin.Client.GetAsync($"api/exams/{exam.Id}").ReadAsync<ExamDetailDto>();
        Assert.Equal([student.Id], detail.Students.Select(s => s.Id));
    }

    [DatabaseFact]
    public async Task Examiner_CanReadGroups_ButNotChangeThem()
    {
        // Arrange
        var student = await StudentAsync(1);
        var group = await CreateAsync(await AdminAsync(), NewName(), student.Id);
        var examiner = await ExaminerAsync();
        var request = new StudentGroupRequest(NewName(), [student.Id]);

        // Act
        var seen = await FindAsync(examiner, group.Id);
        using var create = await examiner.Client.PostAsJsonAsync(GroupsPath, request);
        using var update = await examiner.Client.PutAsJsonAsync($"{GroupsPath}/{group.Id}", request);
        using var delete = await examiner.Client.DeleteAsync($"{GroupsPath}/{group.Id}");

        // Assert
        Assert.Equal([student.Id], seen!.StudentIds);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [DatabaseFact]
    public async Task Student_CannotReadGroups()
    {
        // Arrange
        var student = await StudentAsync(1);

        // Act
        using var response = await student.Client.GetAsync(GroupsPath);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DatabaseFact]
    public async Task DuplicateName_Returns409_InAnyLetterCase()
    {
        // Arrange
        var admin = await AdminAsync();
        var taken = await CreateAsync(admin, NewName());
        var other = await CreateAsync(admin, NewName());
        var sameName = new StudentGroupRequest(taken.Name.ToUpperInvariant(), []);

        // Act
        using var create = await admin.Client.PostAsJsonAsync(GroupsPath, sameName);
        using var rename = await admin.Client.PutAsJsonAsync($"{GroupsPath}/{other.Id}", sameName);
        using var ownName = await admin.Client.PutAsJsonAsync($"{GroupsPath}/{taken.Id}", sameName);

        // Assert: a group may still change the letter case of its own name.
        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownName.StatusCode);
    }

    [DatabaseFact]
    public async Task AnIdThatIsNotAnActiveStudent_Returns400()
    {
        // Arrange
        var admin = await AdminAsync();
        var examiner = await ExaminerAsync();
        var inactive = await NewUserAsync(UserRole.Student);
        await SetActiveAsync(admin, inactive, isActive: false);
        var group = await CreateAsync(admin, NewName());

        foreach (var id in new[] { examiner.Id, inactive.Id, int.MaxValue })
        {
            // Act
            var request = new StudentGroupRequest(NewName(), [id]);
            using var create = await admin.Client.PostAsJsonAsync(GroupsPath, request);
            using var update = await admin.Client.PutAsJsonAsync($"{GroupsPath}/{group.Id}", request);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        }
        Assert.Equal(group.Name, (await FindAsync(admin, group.Id))!.Name);
    }

    [DatabaseFact]
    public async Task NameOutside2To80CharactersAfterTrimming_OrTooManyStudents_Returns400()
    {
        // Arrange
        var admin = await AdminAsync();
        StudentGroupRequest[] invalid =
        [
            new(" A ", []),
            new(new string('a', 81), []),
            new(null!, []),
            new(NewName(), null!),
            new(NewName(), [.. Enumerable.Range(1, 501)]),
        ];

        foreach (var request in invalid)
        {
            // Act
            using var response = await admin.Client.PostAsJsonAsync(GroupsPath, request);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [DatabaseFact]
    public async Task ADeactivatedMember_IsHidden_AndStaysInTheGroupWhenItIsEdited()
    {
        // Arrange
        var admin = await AdminAsync();
        var active = await StudentAsync(1);
        var deactivated = await NewUserAsync(UserRole.Student);
        var group = await CreateAsync(admin, NewName(), active.Id, deactivated.Id);
        await SetActiveAsync(admin, deactivated, isActive: false);

        // Act: the form only knows the active student, so it sends only that id.
        var whileInactive = await FindAsync(admin, group.Id);
        var updated = await UpdateAsync(admin, group.Id, NewName(), active.Id);
        // A form opened before the deactivation still sends both ids; that is no new member, so no error.
        await UpdateAsync(admin, group.Id, NewName(), active.Id, deactivated.Id);
        await SetActiveAsync(admin, deactivated, isActive: true);
        var afterReactivation = await FindAsync(admin, group.Id);

        // Assert
        Assert.Equal([active.Id], whileInactive!.StudentIds);
        Assert.Equal([active.Id], updated.StudentIds);
        Assert.Equal([active.Id, deactivated.Id], afterReactivation!.StudentIds);
    }

    [DatabaseFact]
    public async Task TwoEditsAtTheSameTime_LeaveTheMembersOfTheLaterOne()
    {
        // Arrange: another edit keeps only the second student and has not committed yet.
        var admin = await AdminAsync();
        var first = await StudentAsync(1);
        var second = await StudentAsync(2);
        var group = await CreateAsync(admin, NewName(), first.Id, second.Id);
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var otherEdit = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"StudentGroups\" WHERE \"Id\" = {group.Id} FOR UPDATE");
        await db
            .StudentGroupMembers.Where(m => m.StudentGroupId == group.Id && m.StudentId == first.Id)
            .ExecuteDeleteAsync();

        // Act: this edit keeps only the first student. It must wait for the other one, not finish before it.
        var edit = UpdateAsync(admin, group.Id, group.Name, first.Id);
        await Task.WhenAny(edit, Task.Delay(TimeSpan.FromSeconds(1)));
        await otherEdit.CommitAsync();
        await edit;

        // Assert: it saw the removal and added the first student back, so the group is not left empty.
        Assert.Equal([first.Id], (await FindAsync(admin, group.Id))!.StudentIds);
    }

    [DatabaseFact]
    public async Task UnknownGroup_Returns404()
    {
        // Arrange
        var admin = await AdminAsync();
        var path = $"{GroupsPath}/{int.MaxValue}";

        // Act
        using var update = await admin.Client.PutAsJsonAsync(path, new StudentGroupRequest(NewName(), []));
        using var delete = await admin.Client.DeleteAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [DatabaseFact]
    public async Task DemoData_HasOneGroupWithBothDemoStudents()
    {
        // Arrange
        var examiner = await ExaminerAsync();
        int[] demoStudents = [(await StudentAsync(1)).Id, (await StudentAsync(2)).Id];

        // Act
        var groups = await ListAsync(examiner);

        // Assert
        Assert.Equal(demoStudents.Order(), groups.Single(group => group.Name == "BCA Semester 5").StudentIds);
    }

    /// <summary>Unique, because all tests share one database.</summary>
    private static string NewName() => $"Group {Guid.NewGuid():N}";

    private static Task<List<StudentGroupDto>> ListAsync(LoggedInUser user) =>
        user.Client.GetAsync(GroupsPath).ReadAsync<List<StudentGroupDto>>();

    private static async Task<StudentGroupDto?> FindAsync(LoggedInUser user, int id) =>
        (await ListAsync(user)).SingleOrDefault(group => group.Id == id);

    private static Task<StudentGroupDto> CreateAsync(LoggedInUser admin, string name, params int[] studentIds) =>
        admin.Client.PostAsJsonAsync(GroupsPath, new StudentGroupRequest(name, studentIds)).ReadAsync<StudentGroupDto>();

    private static Task<StudentGroupDto> UpdateAsync(
        LoggedInUser admin,
        int id,
        string name,
        params int[] studentIds
    ) =>
        admin
            .Client.PutAsJsonAsync($"{GroupsPath}/{id}", new StudentGroupRequest(name, studentIds))
            .ReadAsync<StudentGroupDto>();

    private static Task<UserDto> SetActiveAsync(LoggedInUser admin, LoggedInUser user, bool isActive) =>
        admin
            .Client.PatchAsJsonAsync($"api/users/{user.Id}/status", new UpdateUserStatusRequest(isActive))
            .ReadAsync<UserDto>();
}
