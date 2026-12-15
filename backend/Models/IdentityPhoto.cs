using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// One of the three photos (centre, left, right) taken in the pre-exam check of an exam that requires the
/// camera. The examiner of the exam and admins compare them with the camera clips; like the clips, they are
/// evidence for review and never change marks.
/// </summary>
public class IdentityPhoto
{
    public long Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public IdentityPose Pose { get; set; }

    /// <summary>Always "image/jpeg": the server only accepts JPEG files.</summary>
    [MaxLength(100)]
    public required string ContentType { get; set; }

    public int SizeBytes { get; set; }

    /// <summary>Server receive time.</summary>
    public DateTime CapturedAtUtc { get; set; }

    /// <summary>The image itself. List queries select the other columns only.</summary>
    public required byte[] Data { get; set; }
}
