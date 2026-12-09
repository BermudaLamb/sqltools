namespace SqlTools.SqlBreakdown.Utilities;

public static partial class SqlUtils
{
    /// <summary>
    /// Indents every line of a block of SQL, such as a clause body or a CTE's query, for
    /// writing it under its keyword.
    /// </summary>
    /// <remarks>
    /// The indentation the continuation lines share is removed first, so the lines of a
    /// multi-line clause line up under the first, and anything nested inside it (a
    /// <c>CASE</c>, a subquery) keeps its shape relative to the rest. Blank lines stay
    /// blank. A single-line block comes back as <paramref name="indent"/> followed by the
    /// text, unchanged.
    /// </remarks>
    /// <param name="text">The block, one line or several. Line breaks may be <c>\n</c> or <c>\r\n</c>.</param>
    /// <param name="indent">What to put in front of each line, such as five spaces.</param>
    /// <returns>The indented block, its lines joined with <see cref="Environment.NewLine"/>.</returns>
    public static string IndentBlock(string? text, string indent)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('\n'))
        {
            return indent + text;
        }

        var lines = text.Replace("\r\n", "\n").Split('\n');
        var shared = lines
            .Skip(1)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(LeadingWhitespace)
            .DefaultIfEmpty(0)
            .Min();

        var indented = lines.Select((line, index) =>
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return string.Empty;
            }

            var body = index == 0 ? line.TrimStart() : line[shared..];
            return indent + body.TrimEnd();
        });

        return string.Join(Environment.NewLine, indented);
    }

    private static int LeadingWhitespace(string line)
    {
        var count = 0;
        while (count < line.Length && char.IsWhiteSpace(line[count]))
        {
            count++;
        }

        return count;
    }
}
