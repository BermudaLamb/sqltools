using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// What the Redshift breakdowns share (#182): reading a statement with the setup before it and the cleanup after it,
/// refusing what Redshift doesn't have, and writing a clause with its comment.
/// </summary>
internal static class RedshiftParsing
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
    /// SET and CREATE statements before it are its setup clauses, each with its semicolon, and the DROP statements after
    /// it its finish clauses. A statement with what Redshift doesn't have, such as RETURNING, is refused, saying so.
    /// </summary>
    internal static bool TryParse<T>(string sql, string form, Func<string, T?> read, out T result, out string errorMessage)
        where T : SqlBreakdownBase
    {
        result = null!;
        errorMessage = $"Could not parse the Redshift statement. Expected: {form}";
        if (string.IsNullOrWhiteSpace(sql)) return false;

        try
        {
            var statements = ScriptSplitter.Split(sql);
            var main = statements.FindLastIndex(statement => !StartsWith(statement, "DROP"));
            if (main < 0 || !statements.GetRange(0, main).TrueForAll(statement => StartsWith(statement, "SET", "CREATE")))
            {
                return false;
            }

            if (Unsupported(statements[main]) is { } unsupported)
            {
                errorMessage = unsupported;
                return false;
            }

            if (read(statements[main]) is not { } breakdown) return false;

            breakdown.SetupClauses.InsertRange(0, statements.GetRange(0, main).ConvertAll(RedshiftText.Terminated));
            breakdown.FinishClauses = new ArrayList(statements.GetRange(main + 1, statements.Count - main - 1));
            breakdown.RawSql = sql.Trim();
            result = breakdown;
            errorMessage = string.Empty;
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            errorMessage = "Reading the Redshift statement took too long.";
            return false;
        }
    }

    /// <summary>
    /// Why Redshift can't run <paramref name="statement"/>, an INSERT, UPDATE or DELETE: it has no <c>RETURNING</c>
    /// and no <c>ON CONFLICT</c>, which PostgreSQL has. Null when it has neither.
    /// </summary>
    internal static string? Unsupported(string statement)
    {
        var tokens = RedshiftText.Tokenize(statement);
        if (!tokens[0].IsAny("INSERT", "UPDATE", "DELETE", "WITH")) return null;

        for (var k = 0; k < tokens.Count; k++)
        {
            if (tokens[k].Depth > 0) continue;
            if (tokens[k].Is("RETURNING"))
            {
                return "Redshift has no RETURNING clause: query the rows after the statement instead.";
            }

            if (tokens[k].Is("ON") && k + 1 < tokens.Count && tokens[k + 1].Is("CONFLICT"))
            {
                return "Redshift has no ON CONFLICT clause: use MERGE, or a DELETE and an INSERT, instead.";
            }
        }

        return null;
    }

    /// <summary>
    /// Puts <paramref name="text"/> in <paramref name="clause"/> without its comments, and the comments of
    /// <paramref name="commented"/>, or of the text when that's null, in the clause's comment.
    /// </summary>
    internal static void Fill(ISqlClause clause, string text, string? commented = null)
    {
        clause.Clause = RedshiftText.WithoutComments(text, out var comment);
        if (commented is not null) RedshiftText.WithoutComments(commented, out comment);
        clause.Comment = comment;
    }

    /// <summary>The comments there are, each on its own line; null when there are none.</summary>
    internal static string? Comments(params string?[] comments)
        => string.Join('\n', comments.Where(comment => !string.IsNullOrEmpty(comment))) is { Length: > 0 } joined ? joined : null;

    /// <summary>A copy of <paramref name="clause"/>.</summary>
    internal static SqlClause Copy(SqlClause clause) => new() { Clause = clause.Clause, Comment = clause.Comment };

    /// <summary>An option's clause, such as <c>FORMAT AS CSV</c>, its comments apart and without the comma after it.</summary>
    internal static SqlClause Option(string text)
    {
        var clause = new SqlClause();
        Fill(clause, text);
        clause.Clause = clause.Clause?.TrimEnd(',').TrimEnd();
        return clause;
    }

    /// <summary>The parts as one clause, on one line, with their comments together.</summary>
    internal static SqlClause Join(List<string> parts)
    {
        var clauses = parts.ConvertAll(Option);
        return new SqlClause
        {
            Clause = string.Join(' ', clauses.Select(clause => clause.Clause)),
            Comment = Comments([.. clauses.Select(clause => clause.Comment)]),
        };
    }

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
        if (!string.IsNullOrWhiteSpace(clause.Comment)) sb.AppendLine(RedshiftText.Indent(clause.Comment, indent));
        sb.AppendLine(RedshiftText.Indent(clause.Clause, indent));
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
        => RedshiftText.Tokenize(statement) is [var first, ..] && first.IsAny(words);
}
