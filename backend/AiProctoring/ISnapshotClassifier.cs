namespace ExamSphere.Api.AiProctoring;

/// <summary>Reviews one webcam snapshot. An interface, so the worker can be tested without the AI service.</summary>
public interface ISnapshotClassifier
{
    /// <summary>
    /// The verdict, or null when there is none: the service refused, ran out of tokens, or is unavailable or
    /// rejected the API key (logged by the implementation). Other failures throw.
    /// </summary>
    Task<SnapshotVerdict?> ClassifyAsync(ReadOnlyMemory<byte> jpeg, CancellationToken cancellationToken);
}
