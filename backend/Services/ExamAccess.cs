using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

namespace ExamSphere.Api.Services;

/// <summary>Single place for the rule "admins see every exam, examiners see only the exams they created".</summary>
public static class ExamAccess
{
    public static IQueryable<Examination> VisibleTo(this IQueryable<Examination> exams, CurrentUser user) =>
        user.Role == UserRole.Admin ? exams : exams.Where(e => e.CreatedById == user.Id);
}
