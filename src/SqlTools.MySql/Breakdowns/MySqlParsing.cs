using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlServer;
using StatementParser = SqlTools.Statements.MySql.StatementParser;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// What the MySQL breakdowns share (#178): Parse, which throws when TryParse fails; the TryParse prelude of the
/// INSERT, UPDATE, DELETE and CALL breakdowns; and writing the ORDER BY and LIMIT of an UPDATE or DELETE.
/// </summary>
internal static class MySqlParsing
{
    private static readonly StatementParser Parser = new();

    /// <summary>Reads a statement's text once the prelude has run.</summary>
    internal delegate bool Reader<T>(string sql, out T? result, out string errorMessage);

    /// <summary>A breakdown's TryParse.</summary>
    internal delegate bool Attempt<T>(string sql, out T result, out string errorMessage);

    /// <summary>
    /// Runs <paramref name="tryParse"/> and gives its result, throwing when it fails.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    internal static T Parse<T>(string sql, string what, Attempt<T> tryParse)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        return tryParse(sql, out var result, out var error) ? result : throw new FormatException($"Failed to parse {what}: {error}");
    }

    /// <summary>
    /// Checks that the statement starts with <paramref name="keyword"/>, takes off its setup and finish clauses and
    /// closing semicolon, and reads the rest with <paramref name="read"/>. A throw is a failed parse. The clauses are
    /// taken off by <paramref name="parser"/>, MySQL's when it's null.
    /// </summary>
    internal static bool TryParse<T>(string sql, string keyword, Reader<T> read, out T result, out string errorMessage, StatementParser? parser = null)
        where T : SqlBreakdownBase
    {
        result = null!;
        try
        {
            if (!ParsePreparation.TryRunPrelude(sql, parser ?? Parser, $@"^\s*{keyword}\b", keyword, out var body, out var setup, out var finish, out errorMessage)
                || !read(body, out var parsed, out errorMessage)
                || parsed is null)
            {
                return false;
            }

            parsed.SetupClauses = setup;
            parsed.FinishClauses = finish;
            result = parsed;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"Unexpected error during parsing: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Puts <paramref name="text"/> in <paramref name="clause"/>, its comments, by the rules of <paramref name="parser"/>
    /// (MySQL's when it's null), in the clause's comment. Empty text leaves the clause as it is.
    /// </summary>
    internal static void Fill(ISqlClause clause, string text, StatementParser? parser = null)
    {
        if (!string.IsNullOrEmpty(text))
        {
            (parser ?? Parser).PopulateClauseWithComments(text, clause);
        }
    }

    /// <summary><paramref name="text"/> without MySQL's comments, trimmed.</summary>
    internal static string WithoutComments(string text) => Parser.RemoveSqlComments(text).Trim();

    /// <summary>
    /// <paramref name="sql"/> followed by the ORDER BY and LIMIT of a single-table UPDATE or DELETE, when they're there.
    /// </summary>
    internal static string WithOrderAndLimit(string sql, SqlClause orderBy, SqlClause limit)
    {
        var sb = new StringBuilder(sql);
        if (!string.IsNullOrWhiteSpace(orderBy.Clause))
        {
            sb.AppendLine("ORDER BY ");
            sb.AppendLine(SqlUtils.IndentBlock(orderBy.Clause, "     ", SqlTextRules.BackslashEscapes | SqlTextRules.HashComments));
        }

        if (!string.IsNullOrWhiteSpace(limit.Clause))
        {
            sb.AppendLine($"LIMIT {limit.Clause}");
        }

        return sb.ToString();
    }
}
