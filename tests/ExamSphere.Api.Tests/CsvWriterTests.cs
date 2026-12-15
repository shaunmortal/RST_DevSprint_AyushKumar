using System.Text;

using ExamSphere.Api.Services.Csv;

namespace ExamSphere.Api.Tests;

public class CsvWriterTests
{
    [Fact]
    public void FormatField_LeavesPlainTextUnchanged()
    {
        var field = CsvWriter.FormatField("Rahul Verma");

        Assert.Equal("Rahul Verma", field);
    }

    [Fact]
    public void FormatField_WritesNullAsAnEmptyField()
    {
        var field = CsvWriter.FormatField(null);

        Assert.Equal(string.Empty, field);
    }

    [Theory]
    [InlineData("Sharma, Priya", "\"Sharma, Priya\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("first\nsecond", "\"first\nsecond\"")]
    [InlineData("first\r\nsecond", "\"first\r\nsecond\"")]
    public void FormatField_QuotesCommasQuotesAndLineBreaks(string value, string expected)
    {
        var field = CsvWriter.FormatField(value);

        Assert.Equal(expected, field);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tcmd", "'\tcmd")]
    [InlineData("\rcmd", "\"'\rcmd\"")]
    public void FormatField_PrefixesFormulaStartsWithAnApostrophe(string value, string expected)
    {
        var field = CsvWriter.FormatField(value);

        Assert.Equal(expected, field);
    }

    [Theory]
    [InlineData("a=b")]
    [InlineData("5-3")]
    [InlineData("name@example.com")]
    public void FormatField_OnlyGuardsTheFirstCharacter(string value)
    {
        var field = CsvWriter.FormatField(value);

        Assert.Equal(value, field);
    }

    [Fact]
    public void Write_StartsWithAUtf8ByteOrderMarkAndEndsEveryRowWithCrlf()
    {
        string?[][] rows = [["Asha", "10"], ["Ravi, K", null]];

        var bytes = CsvWriter.Write(["Name", "Score"], rows);

        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        Assert.Equal("Name,Score\r\nAsha,10\r\n\"Ravi, K\",\r\n", Encoding.UTF8.GetString(bytes[3..]));
    }

    [Fact]
    public void Write_KeepsNonAsciiTextAsUtf8()
    {
        string?[][] rows = [["Ananya Gupta", "अनन्या"]];

        var bytes = CsvWriter.Write(["Name", "Hindi"], rows);

        Assert.Equal("Name,Hindi\r\nAnanya Gupta,अनन्या\r\n", Encoding.UTF8.GetString(bytes[3..]));
    }

    [Fact]
    public void Write_WithoutRows_WritesOnlyTheHeader()
    {
        var bytes = CsvWriter.Write(["Subject", "Question"], []);

        Assert.Equal("Subject,Question\r\n", Encoding.UTF8.GetString(bytes[3..]));
    }
}
