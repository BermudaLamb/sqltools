using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.SapAse;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// What the SAP ASE breakdowns share (#183): reading a statement with the setup before it and the cleanup after it,
/// refusing what ASE doesn't have, and writing a clause with its comment.
/// </summary>
internal static class AseParsing
{
    internal const string Margin = "     ";

    /// <summary>A breakdown's TryParse.</summary>
    internal delegate bool Attempt<T>(string sql, out T result, out string errorMessage);

    /// <summary>
    /// Gives what <paramref name="attempt"/> reads, and throws when it can't.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    internal static T Parse<T>(string sql, Attempt<T> attempt)
    {
        if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        if (!attempt(sql, out var result, out var errorMessage)) throw new FormatException(errorMessage);
        return result;
    }

    /// <summary>
    /// Reads the statement in <paramref name="sql"/> with <paramref name="read"/>, which gives null when it can't. The
    /// SET, DECLARE and CREATE statements before it are its setup clauses, and the DROP statements after it its finish
    /// clauses. A statement with what ASE doesn't have, such as a CTE or an OUTPUT clause, is refused, saying so.
    /// </summary>
    internal static bool TryParse<T>(string sql, string form, Func<string, T?> read, out T result, out string errorMessage)
        where T : SqlBreakdownBase
    {
        result = null!;
        errorMessage = $"Could not parse the SAP ASE statement. Expected: {form}";
        if (string.IsNullOrWhiteSpace(sql)) return false;

        try
        {
            var statements = ScriptSplitter.Split(sql).ConvertAll(statement => statement.Sql);
            var main = statements.FindLastIndex(statement => !StartsWith(statement, "DROP"));
            if (main < 0 || !statements.GetRange(0, main).TrueForAll(statement => StartsWith(statement, "SET", "DECLARE", "CREATE")))
            {
                return false;
            }

            if (AseFeatures.Unsupported(statements[main]) is { } unsupported)
            {
                errorMessage = unsupported;
                return false;
            }

            if (read(statements[main]) is not { } breakdown) return false;

            breakdown.SetupClauses.InsertRange(0, statements.GetRange(0, main));
            breakdown.FinishClauses = new ArrayList(statements.GetRange(main + 1, statements.Count - main - 1));
            breakdown.RawSql = sql.Trim();
            result = breakdown;
            errorMessage = string.Empty;
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            errorMessage = "Reading the SAP ASE statement took too long.";
            return false;
        }
    }

    /// <summary>
    /// Puts <paramref name="text"/> in <paramref name="clause"/> without its comments, and the comments of
    /// <paramref name="commented"/>, or of the text when that's null, in the clause's comment.
    /// </summary>
    internal static void Fill(ISqlClause clause, string text, string? commented = null)
    {
        clause.Clause = AseText.WithoutComments(text, out var comment);
        if (commented is not null) AseText.WithoutComments(commented, out comment);
        clause.Comment = comment;
    }

    /// <summary>The comments there are, each on its own line; null when there are none.</summary>
    internal static string? Comments(params string?[] comments)
        => string.Join('\n', comments.Where(comment => !string.IsNullOrEmpty(comment))) is { Length: > 0 } joined ? joined : null;

    /// <summary>A copy of <paramref name="clause"/>.</summary>
    internal static SqlClause Copy(SqlClause clause) => new() { Clause = clause.Clause, Comment = clause.Comment };

    /// <summary>Whether <paramref name="clause"/> has text.</summary>
    internal static bool IsUsed(ISqlClause clause) => !string.IsNullOrWhiteSpace(clause.Clause);

    /// <summary>
    /// Appends a keyword's line, then the clause's comment and text, indented. Without a keyword the text is at the
    /// margin. An empty clause is left out.
    /// </summary>
    internal static void Append(StringBuilder sb, string keyword, ISqlClause clause)
    {
        if (!IsUsed(clause)) return;

        var indent = keyword.Length == 0 ? string.Empty : Margin;
        if (keyword.Length > 0) sb.Append(keyword).Append(' ').AppendLine();
        if (!string.IsNullOrWhiteSpace(clause.Comment)) sb.AppendLine(AseText.Indent(clause.Comment, indent));
        sb.AppendLine(AseText.Indent(clause.Clause, indent));
    }

    /// <summary>
    /// Appends the clause's comment, then <paramref name="prefix"/> and the clause's text on one line. An empty clause
    /// is left out.
    /// </summary>
    internal static void AppendLine(StringBuilder sb, string prefix, ISqlClause clause)
    {
        if (!IsUsed(clause)) return;

        if (!string.IsNullOrWhiteSpace(clause.Comment)) sb.AppendLine(clause.Comment);
        sb.Append(prefix).AppendLine(clause.Clause);
    }

    private static bool StartsWith(string statement, params string[] words)
        => AseText.Tokenize(statement) is [var first, ..] && first.IsAny(words);
}
