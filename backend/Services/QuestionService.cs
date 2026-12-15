using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Question bank. Examiners create and edit only their own questions; administrators can view all of them.
/// </summary>
public sealed class QuestionService(AppDbContext db, TimeProvider clock)
{
    private const int OptionCount = 4;
    private const int MaxOptionLength = 500;

    /// <summary>
    /// Questions visible to the user, filtered. <paramref name="examinerId"/> keeps one examiner's questions;
    /// it is applied on top of the visibility rule, so an examiner can never see another examiner's bank.
    /// </summary>
    public async Task<List<QuestionDto>> ListAsync(
        CurrentUser user,
        int? subjectId,
        Difficulty? difficulty,
        string? search,
        int? examinerId,
        CancellationToken cancellationToken
    )
    {
        var query = VisibleTo(user).AsNoTracking();
        if (subjectId is not null)
        {
            query = query.Where(q => q.SubjectId == subjectId);
        }
        if (examinerId is not null)
        {
            query = query.Where(q => q.CreatedById == examinerId);
        }
        if (difficulty is not null)
        {
            query = query.Where(q => q.Difficulty == difficulty);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(q => EF.Functions.ILike(q.Text, $"%{search.Trim()}%"));
        }

        var questions = await query
            .Include(q => q.Subject)
            .Include(q => q.Options)
            .OrderByDescending(q => q.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return questions.ConvertAll(QuestionDto.From);
    }

    public async Task<QuestionDto> GetAsync(int id, CurrentUser user, CancellationToken cancellationToken) =>
        QuestionDto.From(await FindAsync(id, user, cancellationToken));

    public async Task<QuestionDto> CreateAsync(
        QuestionRequest request,
        CurrentUser examiner,
        CancellationToken cancellationToken
    )
    {
        var options = ValidateOptions(request.Options);
        await EnsureSubjectExistsAsync(request.SubjectId, cancellationToken);

        var question = new Question
        {
            SubjectId = request.SubjectId,
            Text = request.Text.Trim(),
            Marks = request.Marks,
            Difficulty = request.Difficulty!.Value,
            CreatedById = examiner.Id,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            Options = options
                .Select(
                    (text, index) =>
                        new QuestionOption
                        {
                            Text = text,
                            IsCorrect = index == request.CorrectOptionIndex,
                            DisplayOrder = index + 1,
                        }
                )
                .ToList(),
        };
        db.Questions.Add(question);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(question.Id, examiner, cancellationToken);
    }

    public async Task<QuestionDto> UpdateAsync(
        int id,
        QuestionRequest request,
        CurrentUser examiner,
        CancellationToken cancellationToken
    )
    {
        var options = ValidateOptions(request.Options);
        await EnsureSubjectExistsAsync(request.SubjectId, cancellationToken);
        var question = await FindOwnedAsync(id, examiner, cancellationToken);

        if (await db.ExamAttempts.AnyAsync(a => a.Examination.Questions.Any(eq => eq.QuestionId == id), cancellationToken))
        {
            throw ApiException.Conflict("Students have already attempted an exam with this question, so it cannot be edited.");
        }
        if (
            request.Marks != question.Marks
            && await db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id, cancellationToken)
        )
        {
            throw ApiException.Conflict("This question is part of an exam. Remove it from the exam before changing its marks.");
        }

        question.SubjectId = request.SubjectId;
        question.Text = request.Text.Trim();
        question.Marks = request.Marks;
        question.Difficulty = request.Difficulty!.Value;
        // Update options in place so their ids, which saved answers point to, stay the same.
        foreach (var option in question.Options)
        {
            var index = option.DisplayOrder - 1;
            option.Text = options[index];
            option.IsCorrect = index == request.CorrectOptionIndex;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, examiner, cancellationToken);
    }

    public async Task DeleteAsync(int id, CurrentUser examiner, CancellationToken cancellationToken)
    {
        var question = await FindOwnedAsync(id, examiner, cancellationToken);
        if (await db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id, cancellationToken))
        {
            throw ApiException.Conflict("This question is used in an exam. Remove it from the exam before deleting it.");
        }

        db.Questions.Remove(question);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Question> VisibleTo(CurrentUser user) =>
        user.Role == UserRole.Admin ? db.Questions : db.Questions.Where(q => q.CreatedById == user.Id);

    /// <summary>Another examiner's question is reported as "not found" so its existence is not revealed.</summary>
    private async Task<Question> FindAsync(int id, CurrentUser user, CancellationToken cancellationToken) =>
        await VisibleTo(user)
            .Include(q => q.Subject)
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken)
        ?? throw ApiException.NotFound($"Question {id} was not found.");

    private async Task<Question> FindOwnedAsync(int id, CurrentUser examiner, CancellationToken cancellationToken) =>
        await db
            .Questions.Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id && q.CreatedById == examiner.Id, cancellationToken)
        ?? throw ApiException.NotFound($"Question {id} was not found.");

    private async Task EnsureSubjectExistsAsync(int subjectId, CancellationToken cancellationToken)
    {
        if (!await db.Subjects.AnyAsync(s => s.Id == subjectId, cancellationToken))
        {
            throw ApiException.BadRequest($"Subject {subjectId} does not exist.");
        }
    }

    private static List<string> ValidateOptions(IReadOnlyList<string> rawOptions)
    {
        var options = rawOptions.Select(o => o?.Trim() ?? string.Empty).ToList();
        if (options.Count != OptionCount)
        {
            throw ApiException.BadRequest($"A question must have exactly {OptionCount} options.");
        }
        if (options.Any(o => o.Length is 0 or > MaxOptionLength))
        {
            throw ApiException.BadRequest($"Each option must be between 1 and {MaxOptionLength} characters.");
        }
        if (options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != OptionCount)
        {
            throw ApiException.BadRequest("All four options must be different.");
        }
        return options;
    }
}
