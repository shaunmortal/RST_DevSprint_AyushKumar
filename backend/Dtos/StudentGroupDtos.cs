using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Dtos;

/// <summary>A student group with the ids of its active students: only those can be assigned to an exam.</summary>
public sealed record StudentGroupDto(int Id, string Name, IReadOnlyList<int> StudentIds);

/// <summary>Create or update a student group. StudentIds is the whole list of members, not a change to it.</summary>
public sealed record StudentGroupRequest(
    [Required, StringLength(StudentGroupLimits.MaxNameLength, MinimumLength = StudentGroupLimits.MinNameLength)]
        string Name,
    [Required, MaxLength(StudentGroupLimits.MaxStudents, ErrorMessage = StudentGroupLimits.TooManyStudentsMessage)]
        IReadOnlyList<int> StudentIds
)
{
    /// <summary>Trimmed here, so that the length limits apply to the name that is stored.</summary>
    public string Name { get; init; } = Name?.Trim()!;
}

public static class StudentGroupLimits
{
    public const int MinNameLength = 2;

    public const int MaxNameLength = 80;

    /// <summary>The same as for one exam, so that a whole group always fits into an exam.</summary>
    public const int MaxStudents = ExamLimits.MaxStudents;

    /// <summary>Validation message; {1} is the limit.</summary>
    public const string TooManyStudentsMessage = "A student group can have at most {1} students.";
}
