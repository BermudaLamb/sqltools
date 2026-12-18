using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

public static partial class SqlUtils
{
    // Characters no text should hold, standing in for the line breaks of strings while the lines around them are indented.
    private const char LineFeedMark = '\uFDD2';
    private const char CarriageReturnMark = '\uFDD3';

    /// <summary>
    /// Indents every line of a block of SQL, such as a clause body or a CTE's query, for
    /// writing it under its keyword.
    /// </summary>
    /// <remarks>
    /// The indentation the continuation lines share is removed first, so the lines of a
    /// multi-line clause line up under the first, and anything nested inside it (a
    /// <c>CASE</c>, a subquery) keeps its shape relative to the rest. Blank lines stay
    /// blank. A single-line block comes back as <paramref name="indent"/> followed by the
    /// text, unchanged. The lines inside a string or a quoted name are part of its value, so they
    /// stay exactly as they are (#230).
    /// </remarks>
    /// <param name="text">The block, one line or several. Line breaks may be <c>\n</c> or <c>\r\n</c>.</param>
    /// <param name="indent">What to put in front of each line, such as five spaces.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <returns>The indented block, its lines joined with <see cref="Environment.NewLine"/>.</returns>
    public static string IndentBlock(string? text, string indent, SqlTextRules rules = SqlTextRules.None)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('\n'))
        {
            return indent + text;
        }

        var lines = MarkQuotedLineBreaks(text, rules).Replace("\r\n", "\n").Split('\n');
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

        return string.Join(Environment.NewLine, indented)
            .Replace(LineFeedMark, '\n')
            .Replace(CarriageReturnMark, '\r');
    }

    /// <summary>
    /// Counts the line breaks in a run of text, such as the whitespace between two words of a query.
    /// </summary>
    /// <remarks>
    /// <c>\r\n</c>, <c>\n</c> and a <c>\r</c> on its own each count as one, so a query with Windows line
    /// breaks has the same lines as one with Unix line breaks (#224).
    /// </remarks>
    /// <param name="text">The text to look through.</param>
    /// <returns>How many line breaks <paramref name="text"/> holds.</returns>
    public static int CountLineBreaks(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
            {
                count++;
            }
        }

        return count;
    }

    private static string MarkQuotedLineBreaks(string text, SqlTextRules rules)
    {
        var marked = new StringBuilder(text);
        foreach (var span in SqlTextSpans.Find(text, rules).Where(span => !span.IsComment))
        {
            marked.Replace('\n', LineFeedMark, span.Start, span.End - span.Start);
            marked.Replace('\r', CarriageReturnMark, span.Start, span.End - span.Start);
        }

        return marked.ToString();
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
