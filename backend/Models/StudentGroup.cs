using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Models;

/// <summary>
/// A named list of students, such as a class, used to pick the students of an exam. It is not linked to any
/// exam: an exam keeps its own list, so changing or deleting a group never changes who can take an exam.
/// </summary>
public class StudentGroup
{
    public int Id { get; set; }

    [MaxLength(80)]
    public required string Name { get; set; }

    public List<StudentGroupMember> Members { get; set; } = [];
}

public class StudentGroupMember
{
    public int StudentGroupId { get; set; }

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
}
