using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class IdentityPhotoRulesTests
{
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 })] // JFIF, as canvas.toBlob writes
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 })] // Exif
    public void IsJpeg_AcceptsBytesThatStartWithTheJpegSignature(byte[] data)
    {
        Assert.True(IdentityPhotoRules.IsJpeg(data));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xFF, 0xD8 })] // too short to hold the signature
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A })] // PNG
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 })] // GIF
    [InlineData(new byte[] { 0x00, 0xFF, 0xD8, 0xFF })] // the signature, but not at the start
    public void IsJpeg_RejectsEverythingElse(byte[] data)
    {
        Assert.False(IdentityPhotoRules.IsJpeg(data));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(IdentityPhotoRules.MaxPhotoBytes, true)]
    [InlineData(0, false)]
    [InlineData(IdentityPhotoRules.MaxPhotoBytes + 1, false)]
    public void IsAllowedSize_AcceptsOneByteUpTo150Kilobytes(long sizeBytes, bool expected)
    {
        Assert.Equal(expected, IdentityPhotoRules.IsAllowedSize(sizeBytes));
    }

    [Fact]
    public void MaxRequestBytes_HasRoomForThreeFullSizePhotos()
    {
        Assert.True(IdentityPhotoRules.MaxRequestBytes > 3 * IdentityPhotoRules.MaxPhotoBytes);
    }

    [Fact]
    public void IsCompleteSet_AcceptsTheThreePosesInAnyOrder()
    {
        Assert.True(IdentityPhotoRules.IsCompleteSet([IdentityPose.Centre, IdentityPose.Left, IdentityPose.Right]));
        Assert.True(IdentityPhotoRules.IsCompleteSet([IdentityPose.Right, IdentityPose.Centre, IdentityPose.Left]));
    }

    [Fact]
    public void IsCompleteSet_RejectsAMissingOrRepeatedPose()
    {
        Assert.False(IdentityPhotoRules.IsCompleteSet([]));
        Assert.False(IdentityPhotoRules.IsCompleteSet([IdentityPose.Centre, IdentityPose.Left]));
        Assert.False(IdentityPhotoRules.IsCompleteSet([IdentityPose.Centre, IdentityPose.Left, IdentityPose.Left]));
        Assert.False(
            IdentityPhotoRules.IsCompleteSet(
                [IdentityPose.Centre, IdentityPose.Left, IdentityPose.Right, IdentityPose.Right]
            )
        );
    }
}
