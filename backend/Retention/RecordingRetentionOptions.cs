using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Retention;

/// <summary>
/// How long webcam recordings are kept, bound from the "RecordingRetention" configuration section (for example the
/// environment variable <c>RecordingRetention__Days=90</c>) and validated when the API starts.
/// </summary>
public sealed class RecordingRetentionOptions
{
    public const string SectionName = "RecordingRetention";
    public const int MaxDays = 3650;

    /// <summary>Days after the end of the exam. 0 keeps the recordings until someone deletes the data by hand.</summary>
    [Range(0, MaxDays, ErrorMessage = "RecordingRetention:Days must be between {1} and {2}.")]
    public int Days { get; set; } = 30;
}
