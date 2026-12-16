using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>An ORDER BY clause's text, read into its columns and their directions (#237).</summary>
internal static partial class OrderByText
{
    /// <summary>
    /// The columns, or null when the text has a comment or an empty column, so it has to be kept as it is.
    /// A direction followed by more, as in <c>DESC NULLS LAST</c>, stays in the column's text.
    /// </summary>
    /// <param name="clause">The clause, without ORDER BY.</param>
    /// <param name="rules">What the dialect's strings and comments have beyond standard SQL.</param>
    internal static List<(string Column, SortDirection Direction)>? Columns(string clause, SqlTextRules rules)
    {
        // A comment mark inside a string gives null too, which only means the text is kept.
        if (clause.Contains("--") || clause.Contains("/*") || (clause.Contains('#') && rules.HasFlag(SqlTextRules.HashComments)))
        {
            return null;
        }

        var code = SqlUtils.CodeOnly(clause, rules);
        var columns = new List<(string, SortDirection)>();
        var start = 0;
        foreach (var end in Commas(code).Append(clause.Length))
        {
            var direction = DirectionAtEnd().Match(code[start..end]);
            var column = (direction.Success ? clause.Substring(start, direction.Index) : clause[start..end]).Trim();
            if (column.Length == 0) return null;

            var descending = direction.Success && direction.Groups["word"].Value.Equals("DESC", StringComparison.OrdinalIgnoreCase);
            columns.Add((column, descending ? SortDirection.Descending : SortDirection.Ascending));
            start = end + 1;
        }

        return columns;
    }

    private static IEnumerable<int> Commas(string code)
    {
        var depth = 0;
        for (var i = 0; i < code.Length; i++)
        {
            switch (code[i])
            {
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                case ',' when depth == 0:
                    yield return i;
                    break;
            }
        }
    }

    // The word has a space or a bracket before it. A quoted name is blanks here, so "a" DESC matches too.
    [GeneratedRegex(@"(?<=[\s)\]])(?<word>ASC|DESC)\s*\z", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex DirectionAtEnd();
}
