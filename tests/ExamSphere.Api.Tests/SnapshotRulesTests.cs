using ExamSphere.Api.AiProctoring;

namespace ExamSphere.Api.Tests;

public class SnapshotRulesTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(SnapshotRules.MaxSnapshotBytes)]
    public void FitsSizeLimit_AcceptsSnapshotsUpToTheLimit(long sizeBytes)
    {
        Assert.True(SnapshotRules.FitsSizeLimit(sizeBytes));
    }

    [Fact]
    public void FitsSizeLimit_RejectsOneByteOverTheLimit()
    {
        Assert.False(SnapshotRules.FitsSizeLimit(SnapshotRules.MaxSnapshotBytes + 1));
    }

    [Fact]
    public void MaxRequestBytes_LeavesRoomForTheMultipartEnvelope()
    {
        Assert.True(SnapshotRules.MaxRequestBytes > SnapshotRules.MaxSnapshotBytes);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 })] // JFIF, what canvas.toBlob writes
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 })] // Exif, what phone cameras write
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF })]
    public void IsJpeg_AcceptsTheJpegSignature(byte[] image)
    {
        Assert.True(SnapshotRules.IsJpeg(image));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xFF, 0xD8 })] // cut off
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A })] // PNG
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 })] // GIF
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 })] // "<svg"
    [InlineData(new byte[] { 0x00, 0xFF, 0xD8, 0xFF })] // the signature, but not at the start
    public void IsJpeg_RejectsOtherFormats(byte[] image)
    {
        Assert.False(SnapshotRules.IsJpeg(image));
    }
}
