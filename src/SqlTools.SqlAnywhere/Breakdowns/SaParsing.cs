using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// What the SQL Anywhere breakdowns share (#184): reading a statement with the setup before it and the cleanup after
/// it, refusing what SQL Anywhere doesn't have, and writing a clause with its comment.
/// </summary>
internal static class SaParsing
{
    internal const string Margin = "     ";

    /// <summary>A breakdown's TryParse in a dialect.</summary>
    internal delegate bool Attempt<T>(string sql, SqlAnywhereSyntax syntax, out T result, out string errorMessage);

    /// <summary>
    /// Gives what <paramref name="attempt"/> reads, and throws when it can't.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    internal static T Parse<T>(string sql, SqlAnywhereSyntax syntax, Attempt<T> attempt)
    {
        if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        if (!attempt(sql, syntax, out var result, out var errorMessage)) throw new FormatException(errorMessage);
        return result;
    }

    /// <summary>
    /// Reads the statement in <paramref name="sql"/> with <paramref name="read"/>, which gives null when it can't. The
    /// SET, DECLARE and CREATE statements before it are its setup clauses, and the DROP statements after it its finish
    /// clauses; in Watcom SQL each ends with a semicolon. A statement with what SQL Anywhere doesn't have is refused,
    /// saying so.
    /// </summary>
    internal static bool TryParse<T>(string sql, SqlAnywhereSyntax syntax, string form, Func<string, T?> read, out T result, out string errorMessage)
        where T : SqlBreakdownBase
    {
        result = null!;
        errorMessage = $"Could not parse the SQL Anywhere statement. Expected: {form}";
        if (string.IsNullOrWhiteSpace(sql)) return false;

        try
        {
            if (SaText.HasSlashComment(sql))
            {
                errorMessage = SaFeatures.SlashCommentNote;
                return false;
            }

            var statements = ScriptSplitter.Split(sql, syntax).ConvertAll(statement => statement.Sql);
            var main = statements.FindLastIndex(statement => !StartsWith(statement, "DROP"));
            if (main < 0 || !statements.GetRange(0, main).TrueForAll(statement => StartsWith(statement, "SET", "DECLARE", "CREATE")))
            {
                return false;
            }

            if (SaFeatures.Unsupported(statements[main], syntax) is { } unsupported)
            {
                errorMessage = unsupported;
                return false;
            }

            if (read(statements[main]) is not { } breakdown) return false;

            // In Watcom SQL each setup statement keeps its semicolon, so the SQL written back reads the same.
            var setup = statements.GetRange(0, main);
            if (syntax == SqlAnywhereSyntax.Watcom) setup = setup.ConvertAll(statement => SqlUtils.TerminateStatement(statement, SaText.Rules));
            breakdown.SetupClauses.InsertRange(0, setup);
            breakdown.FinishClauses = new ArrayList(statements.GetRange(main + 1, statements.Count - main - 1));
            breakdown.RawSql = sql.Trim();
            result = breakdown;
            errorMessage = string.Empty;
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            errorMessage = "Reading the SQL Anywhere statement took too long.";
            return false;
        }
    }

    /// <summary>
    /// Puts <paramref name="text"/> in <paramref name="clause"/> without its comments, and the comments of
    /// <paramref name="commented"/>, or of the text when that's null, in the clause's comment.
    /// </summary>
    internal static void Fill(ISqlClause clause, string text, string? commented = null)
    {
        clause.Clause = SaText.WithoutComments(text, out var comment);
        if (commented is not null) SaText.WithoutComments(commented, out comment);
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
        if (!string.IsNullOrWhiteSpace(clause.Comment)) sb.AppendLine(SaText.Indent(clause.Comment, indent));
        sb.AppendLine(SaText.Indent(clause.Clause, indent));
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

    /// <summary>The words of a DML statement's TOP n or FIRST at <paramref name="at"/>, and the count: null for none.</summary>
    internal static string? RowLimitAt(string statement, List<RegexToken> tokens, ref int at)
    {
        if (SaText.At(tokens, at).Is("FIRST"))
        {
            at++;
            return "1";
        }

        if (!SaText.At(tokens, at).Is("TOP") || !SaText.At(tokens, at + 1).IsCount) return null;

        var count = statement[tokens[at + 1].Start..tokens[at + 1].End];
        at += 2;
        return count;
    }

    private static bool StartsWith(string statement, params string[] words)
        => SaText.Tokenize(statement) is [var first, ..] && first.IsAny(words);
}
