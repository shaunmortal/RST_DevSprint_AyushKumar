using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class SubjectService(AppDbContext db, TimeProvider clock)
{
    public Task<List<SubjectDto>> ListAsync(CancellationToken cancellationToken) =>
        db
            .Subjects.AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SubjectDto(s.Id, s.Name, s.Description, db.Questions.Count(q => q.SubjectId == s.Id)))
            .ToListAsync(cancellationToken);

    public async Task<SubjectDto> CreateAsync(SubjectRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, exceptId: null, cancellationToken);

        var subject = new Subject
        {
            Name = name,
            Description = request.Description?.Trim(),
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
        };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync(cancellationToken);
        return new SubjectDto(subject.Id, subject.Name, subject.Description, QuestionCount: 0);
    }

    public async Task<SubjectDto> UpdateAsync(int id, SubjectRequest request, CancellationToken cancellationToken)
    {
        var subject = await FindAsync(id, cancellationToken);
        var name = request.Name.Trim();
        await EnsureNameIsFreeAsync(name, id, cancellationToken);

        subject.Name = name;
        subject.Description = request.Description?.Trim();
        await db.SaveChangesAsync(cancellationToken);

        var questionCount = await db.Questions.CountAsync(q => q.SubjectId == id, cancellationToken);
        return new SubjectDto(subject.Id, subject.Name, subject.Description, questionCount);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var subject = await FindAsync(id, cancellationToken);
        var inUse =
            await db.Questions.AnyAsync(q => q.SubjectId == id, cancellationToken)
            || await db.Examinations.AnyAsync(e => e.SubjectId == id, cancellationToken);
        if (inUse)
        {
            throw ApiException.Conflict("This subject has questions or exams, so it cannot be deleted.");
        }

        db.Subjects.Remove(subject);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Subject> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Subjects.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
        ?? throw ApiException.NotFound($"Subject {id} was not found.");

    private async Task EnsureNameIsFreeAsync(string name, int? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Subjects.AnyAsync(s => s.Name == name && s.Id != exceptId, cancellationToken))
        {
            throw ApiException.Conflict($"A subject named '{name}' already exists.");
        }
    }
}
