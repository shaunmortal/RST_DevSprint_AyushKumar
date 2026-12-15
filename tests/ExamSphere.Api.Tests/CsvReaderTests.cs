using System.Text;

using ExamSphere.Api.Services.Csv;

namespace ExamSphere.Api.Tests;

public class CsvReaderTests
{
    [Fact]
    public void Read_SplitsRecordsAndFields()
    {
        var rows = CsvReader.Read("Name,Score\r\nAsha,10\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(["Name", "Score"], rows[0].Fields);
        Assert.Equal(["Asha", "10"], rows[1].Fields);
    }

    [Fact]
    public void Read_ReturnsNoRecordsForEmptyText()
    {
        var rows = CsvReader.Read(string.Empty);

        Assert.Empty(rows);
    }

    [Fact]
    public void Read_KeepsCommasDoubledQuotesAndLineBreaksInsideQuotedFields()
    {
        var rows = CsvReader.Read("\"Sharma, Priya\",\"say \"\"hi\"\"\",\"first\r\nsecond\"");

        Assert.Equal(["Sharma, Priya", "say \"hi\"", "first\r\nsecond"], Assert.Single(rows).Fields);
    }

    [Fact]
    public void Read_KeepsEmptyFields()
    {
        var rows = CsvReader.Read("a,,\"\",d,");

        Assert.Equal(["a", "", "", "d", ""], Assert.Single(rows).Fields);
    }

    [Theory]
    [InlineData("a,b\r\nc,d")]
    [InlineData("a,b\nc,d")]
    [InlineData("a,b\rc,d")]
    public void Read_AcceptsCrlfLfAndCrLineEndings(string text)
    {
        var rows = CsvReader.Read(text);

        Assert.Equal([["a", "b"], ["c", "d"]], rows.Select(row => row.Fields));
        Assert.Equal([1, 2], rows.Select(row => row.Line));
    }

    [Fact]
    public void Read_DoesNotAddARecordForTheFinalLineBreak()
    {
        var rows = CsvReader.Read("a,b\r\n");

        Assert.Single(rows);
    }

    [Fact]
    public void Read_SkipsBlankLines_AndKeepsCountingLines()
    {
        var rows = CsvReader.Read("a\r\n\r\n\nb\n");

        Assert.Equal([1, 4], rows.Select(row => row.Line));
        Assert.Equal(["b"], rows[1].Fields);
    }

    [Fact]
    public void Read_CountsLineBreaksInsideQuotedFields()
    {
        var rows = CsvReader.Read("header\r\n\"two\r\nlines\"\r\n\"three\nmore\rlines\"\r\nlast");

        Assert.Equal([1, 2, 4, 7], rows.Select(row => row.Line));
    }

    [Fact]
    public void Read_Throws_WhenAPlainFieldContainsAQuote()
    {
        var error = Assert.Throws<CsvFormatException>(() => CsvReader.Read("a,b\r\nsay \"hi\",c"));

        Assert.Equal(2, error.Line);
        Assert.Equal("A field that contains quotes must be enclosed in quotes.", error.Message);
    }

    [Fact]
    public void Read_Throws_WhenTextFollowsAClosingQuote()
    {
        var error = Assert.Throws<CsvFormatException>(() => CsvReader.Read("a\r\n\"multi\r\nline\"x,b"));

        Assert.Equal(3, error.Line);
        Assert.Equal("A closing quote must be followed by a comma or a line break.", error.Message);
    }

    [Fact]
    public void Read_Throws_WithTheLineWhereAnUnclosedQuotedFieldStarts()
    {
        var error = Assert.Throws<CsvFormatException>(() => CsvReader.Read("a\r\nb\r\n\"never closed\r\nc,d"));

        Assert.Equal(3, error.Line);
        Assert.Equal("A quoted field is not closed.", error.Message);
    }

    [Fact]
    public void Read_ReturnsTheFieldsTheWriterWrote()
    {
        string[] fields = ["Sharma, Priya", "say \"hi\"", "first\r\nsecond", "plain"];
        var bytes = CsvWriter.Write(["A", "B", "C", "D"], [fields]);
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);

        var read = CsvReader.Read(reader.ReadToEnd());

        Assert.Equal(["A", "B", "C", "D"], read[0].Fields);
        Assert.Equal(fields, read[1].Fields);
    }
}
