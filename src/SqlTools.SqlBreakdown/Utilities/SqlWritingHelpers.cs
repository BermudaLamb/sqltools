using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

public static partial class SqlUtils
{
    /// <summary>
    /// Joins comments into one text. A comment that runs to the end of its line gets a line break before the next
    /// comment, which would be part of it otherwise; the others get a space (#230).
    /// </summary>
    /// <param name="comments">The comments, with their marks. Empty ones are left out.</param>
    /// <returns>The joined comments, or null when there are none.</returns>
    public static string? JoinComments(IEnumerable<string?> comments)
    {
        ArgumentNullException.ThrowIfNull(comments);
        var joined = new StringBuilder();
        foreach (var comment in comments)
        {
            if (string.IsNullOrWhiteSpace(comment)) continue;

            if (joined.Length > 0) joined.Append(NeedsLineBreak(joined.ToString(), comment) ? '\n' : ' ');
            joined.Append(comment);
        }

        return joined.Length > 0 ? joined.ToString() : null;
    }

    /// <summary>
    /// A statement with a semicolon at its end, on a line of its own when the statement ends with a comment that
    /// runs to the end of its line (#230). White space at the end is left out, and empty text stays empty.
    /// </summary>
    /// <param name="sql">The statement.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <returns>The statement, ending with a semicolon.</returns>
    public static string TerminateStatement(string? sql, SqlTextRules rules = SqlTextRules.None)
    {
        var text = sql?.TrimEnd() ?? string.Empty;
        if (text.Length == 0) return text;
        if (SqlTextSpans.EndsInLineComment(text, rules)) return $"{text}{Environment.NewLine};";
        return text.EndsWith(';') ? text : $"{text};";
    }

    /// <summary>
    /// The SQL with its strings, quoted names and comments blanked out, so what's left is code at the same positions:
    /// the <c>$9</c> in <c>'$9'</c> isn't a parameter (#240).
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <returns>The code, as long as <paramref name="sql"/>.</returns>
    public static string CodeOnly(string sql, SqlTextRules rules = SqlTextRules.None)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var code = new StringBuilder(sql);
        foreach (var span in SqlTextSpans.Find(sql, rules))
        {
            code.Remove(span.Start, span.End - span.Start).Insert(span.Start, " ", span.End - span.Start);
        }

        return code.ToString();
    }

    /// <summary>
    /// The names of the tables in a FROM clause, each once, as first written (#253): those in its comma list, its
    /// joins, and the FROM clauses of its subqueries. A CTE's name counts as a table, and so does a function's. The
    /// tables of another query after UNION, INTERSECT or EXCEPT aren't in this FROM.
    /// </summary>
    /// <param name="fromClause">The FROM clause, without its keyword.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    /// <returns>The names, without their aliases.</returns>
    public static IReadOnlyList<string> TableNames(string? fromClause, SqlTextRules rules = SqlTextRules.None)
        => string.IsNullOrWhiteSpace(fromClause) ? [] : new TableNameReader(fromClause, rules).Read();

    // Text that isn't marked as a comment stays on the line, where it's still part of the comment before it.
    private static bool NeedsLineBreak(string before, string next)
        => (next.StartsWith("--", StringComparison.Ordinal) || next.StartsWith("/*", StringComparison.Ordinal) || next.StartsWith('#'))
            && SqlTextSpans.EndsInLineComment(before, SqlTextRules.HashComments);
}
