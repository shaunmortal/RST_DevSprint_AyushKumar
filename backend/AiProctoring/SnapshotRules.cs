namespace ExamSphere.Api.AiProctoring;

/// <summary>Pure upload rules for AI review snapshots, with no I/O so they are easy to unit test.</summary>
public static class SnapshotRules
{
    /// <summary>A 320x240 JPEG from the exam screen is about 10-25 KB; this leaves room for a detailed frame.</summary>
    public const int MaxSnapshotBytes = 150 * 1024;

    /// <summary>The whole multipart request: the snapshot plus the form's boundaries and part headers.</summary>
    public const int MaxRequestBytes = 200 * 1024;

    // Every JPEG file starts with the start-of-image marker FF D8, followed by the FF of the next marker.
    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];

    public static bool FitsSizeLimit(long sizeBytes) => sizeBytes <= MaxSnapshotBytes;

    /// <summary>Checks the file's own bytes: the content type a browser declares cannot be trusted.</summary>
    public static bool IsJpeg(ReadOnlySpan<byte> image) => image.StartsWith(JpegSignature);
}
