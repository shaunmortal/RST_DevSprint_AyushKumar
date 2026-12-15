using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class Subject
{
    public int Id { get; set; }

    [MaxLength(100)]
    public required string Name { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
