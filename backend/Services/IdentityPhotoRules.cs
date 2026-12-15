using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

/// <summary>Pure rules for the identity photos of the pre-exam check, with no database access.</summary>
public static class IdentityPhotoRules
{
    public const string ContentType = "image/jpeg";

    /// <summary>The browser sends about 320x240 pixels at JPEG quality 0.8, which is far below this.</summary>
    public const int MaxPhotoBytes = 150 * 1024;

    /// <summary>The whole multipart request: three photos plus the form's boundaries and headers.</summary>
    public const int MaxRequestBytes = (3 * MaxPhotoBytes) + (64 * 1024);

    /// <summary>Every attempt gets exactly one photo of each pose, in this order.</summary>
    public static readonly IReadOnlyList<IdentityPose> RequiredPoses =
    [
        IdentityPose.Centre,
        IdentityPose.Left,
        IdentityPose.Right,
    ];

    // Every JPEG file starts with the SOI marker FF D8 followed by the first segment's FF.
    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];

    /// <summary>
    /// Whether the bytes start like a JPEG file. The file name and the browser's content type are not trusted.
    /// </summary>
    public static bool IsJpeg(ReadOnlySpan<byte> data) => data.StartsWith(JpegSignature);

    /// <summary>A photo must hold some data and be at most <see cref="MaxPhotoBytes"/> long.</summary>
    public static bool IsAllowedSize(long sizeBytes) => sizeBytes is > 0 and <= MaxPhotoBytes;

    /// <summary>Whether the poses are exactly the <see cref="RequiredPoses"/>, each once, in any order.</summary>
    public static bool IsCompleteSet(IEnumerable<IdentityPose> poses)
    {
        var sorted = poses.Order().ToList();
        return sorted.SequenceEqual(RequiredPoses);
    }
}
