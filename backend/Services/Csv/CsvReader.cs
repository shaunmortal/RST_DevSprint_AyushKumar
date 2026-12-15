using System.Text;

namespace ExamSphere.Api.Services.Csv;

/// <summary>One CSV record and the line of the file it starts on (the first line is 1).</summary>
public sealed record CsvRow(int Line, IReadOnlyList<string> Fields);

/// <summary>The text is not valid CSV. <see cref="Line"/> is where the problem was found.</summary>
public sealed class CsvFormatException(int line, string message) : FormatException(message)
{
    public int Line { get; } = line;
}

/// <summary>
/// Reads RFC 4180 CSV. Quoted fields may contain commas, line breaks and doubled quotes (""). Records may end
/// with CRLF, LF or CR, and blank lines are skipped. Line numbers count the line breaks inside quoted fields,
/// so they match what a text editor shows.
/// </summary>
public static class CsvReader
{
    /// <summary>All records of the text. Throws <see cref="CsvFormatException"/> at the first malformed one.</summary>
    public static List<CsvRow> Read(string text) => new Parser(text).ReadAll();

    /// <summary>A single-use cursor over the text that keeps track of the current line.</summary>
    private sealed class Parser(string text)
    {
        private int _position;
        private int _line = 1;

        public List<CsvRow> ReadAll()
        {
            var rows = new List<CsvRow>();
            while (_position < text.Length)
            {
                // A line break where a record should start is a blank line: it has no record.
                if (!SkipLineBreak())
                {
                    var line = _line;
                    rows.Add(new CsvRow(line, ReadRecord()));
                }
            }
            return rows;
        }

        private List<string> ReadRecord()
        {
            var fields = new List<string>();
            while (true)
            {
                fields.Add(Peek() == '"' ? ReadQuotedField() : ReadPlainField());
                if (Peek() != ',')
                {
                    SkipLineBreak();
                    return fields;
                }
                _position++;
            }
        }

        private string ReadPlainField()
        {
            var start = _position;
            while (Peek() is char c && c is not (',' or '\r' or '\n'))
            {
                if (c == '"')
                {
                    throw new CsvFormatException(
                        _line,
                        "Unexpected quote: enclose the whole field in quotes (no space before the opening quote) "
                            + "and double the quotes inside it."
                    );
                }
                _position++;
            }
            return text[start.._position];
        }

        private string ReadQuotedField()
        {
            var startLine = _line;
            var value = new StringBuilder();
            _position++; // the opening quote
            while (_position < text.Length)
            {
                var c = text[_position++];
                if (c != '"')
                {
                    CountLineBreak(c);
                    value.Append(c);
                }
                else if (Peek() == '"')
                {
                    value.Append('"'); // "" stands for one quote
                    _position++;
                }
                else if (Peek() is null or ',' or '\r' or '\n')
                {
                    return value.ToString();
                }
                else
                {
                    throw new CsvFormatException(_line, "A closing quote must be followed by a comma or a line break.");
                }
            }
            throw new CsvFormatException(startLine, "A quoted field is not closed.");
        }

        private char? Peek() => _position < text.Length ? text[_position] : null;

        /// <summary>Counts a line break inside a quoted field. CRLF counts once, on its LF.</summary>
        private void CountLineBreak(char c)
        {
            if (c == '\n' || (c == '\r' && Peek() != '\n'))
            {
                _line++;
            }
        }

        /// <summary>Moves past a CRLF, LF or CR. False when the cursor is not on a line break.</summary>
        private bool SkipLineBreak()
        {
            if (Peek() is not ('\r' or '\n'))
            {
                return false;
            }
            _position += text.AsSpan(_position).StartsWith("\r\n") ? 2 : 1;
            _line++;
            return true;
        }
    }
}
