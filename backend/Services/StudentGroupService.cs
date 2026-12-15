using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Errors;
using Invigilo.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace Invigilo.Api.Services;

/// <summary>Student groups: admins manage them, examiners use them to pick the students of an exam.</summary>
public sealed class StudentGroupService(AppDbContext db)
{
    public Task<List<StudentGroupDto>> ListAsync(CancellationToken cancellationToken) =>
        ToDtos(db.StudentGroups.OrderBy(g => g.Name)).ToListAsync(cancellationToken);

    public async Task<StudentGroupDto> CreateAsync(StudentGroupRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsFreeAsync(request.Name, exceptId: null, cancellationToken);

        var group = new StudentGroup { Name = request.Name };
        await SyncMembersAsync(group, request.StudentIds, cancellationToken);
        db.StudentGroups.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(group.Id, cancellationToken);
    }

    public async Task<StudentGroupDto> UpdateAsync(
        int id,
        StudentGroupRequest request,
        CancellationToken cancellationToken
    )
    {
        // Two edits at once wait for each other on the group row. Without the lock both would compare their
        // list with the same old members, and the group could end up with a mix that nobody asked for.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"StudentGroups\" WHERE \"Id\" = {id} FOR UPDATE",
            cancellationToken
        );
        var group =
            await db.StudentGroups.Include(g => g.Members).FirstOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw NotFound(id);
        await EnsureNameIsFreeAsync(request.Name, id, cancellationToken);

        group.Name = request.Name;
        await SyncMembersAsync(group, request.StudentIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    /// <summary>One statement: the database deletes the memberships with the group; the students stay.</summary>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (await db.StudentGroups.Where(g => g.Id == id).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            throw NotFound(id);
        }
    }

    private async Task<StudentGroupDto> GetAsync(int id, CancellationToken cancellationToken) =>
        await ToDtos(db.StudentGroups.Where(g => g.Id == id)).FirstOrDefaultAsync(cancellationToken)
        ?? throw NotFound(id);

    private static ApiException NotFound(int id) => ApiException.NotFound($"Student group {id} was not found.");

    /// <summary>The name column ignores letter case, so this finds "bca semester 5" for "BCA Semester 5".</summary>
    private async Task EnsureNameIsFreeAsync(string name, int? exceptId, CancellationToken cancellationToken)
    {
        if (await db.StudentGroups.AnyAsync(g => g.Name == name && g.Id != exceptId, cancellationToken))
        {
            throw ApiException.Conflict($"A student group named '{name}' already exists.");
        }
    }

    private async Task SyncMembersAsync(
        StudentGroup group,
        IReadOnlyList<int> studentIds,
        CancellationToken cancellationToken
    )
    {
        var memberIds = group.Members.ConvertAll(m => m.StudentId);
        var addedIds = studentIds.Except(memberIds).ToList();
        var allIds = memberIds.Concat(addedIds).ToList();
        var activeIds = await db
            .Users.Where(u => allIds.Contains(u.Id) && u.Role == UserRole.Student && u.IsActive)
            .Select(u => u.Id)
            .ToHashSetAsync(cancellationToken);
        if (!addedIds.TrueForAll(activeIds.Contains))
        {
            throw ApiException.BadRequest("Only active students can be added to a student group.");
        }

        // The form lists active students only, so a missing id of a deactivated member does not mean "remove".
        group.Members.RemoveAll(m => activeIds.Contains(m.StudentId) && !studentIds.Contains(m.StudentId));
        group.Members.AddRange(addedIds.Select(id => new StudentGroupMember { StudentId = id }));
    }

    private static IQueryable<StudentGroupDto> ToDtos(IQueryable<StudentGroup> groups) =>
        groups
            .AsNoTracking()
            .Select(g => new StudentGroupDto(
                g.Id,
                g.Name,
                g.Members.Where(m => m.Student.Role == UserRole.Student && m.Student.IsActive)
                    .OrderBy(m => m.StudentId)
                    .Select(m => m.StudentId)
                    .ToList()
            ));
}
