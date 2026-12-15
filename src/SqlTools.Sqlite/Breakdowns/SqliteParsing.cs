using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// What SQLite's breakdowns share (#180): the steps of Parse and TryParse around reading the statement itself,
/// and writing a clause with its comment.
/// </summary>
internal static class SqliteParsing
{
    internal const string Indent = "     ";

    private static readonly StatementParser Parser = new();

    /// <summary>A breakdown's own TryParse.</summary>
    internal delegate bool TryParser<T>(string sql, out T result, out string errorMessage);

    /// <summary>
    /// Runs a TryParse and throws when it fails.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    internal static T Parse<T>(string sql, TryParser<T> tryParse)
    {
        if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        return tryParse(sql, out var result, out var error) ? result : throw new FormatException(error);
    }

    /// <summary>
    /// Reads <paramref name="sql"/>'s one statement with <paramref name="read"/>, which gives null when it can't.
    /// It gets names in brackets and backticks in double quotes. CREATE and PRAGMA statements before it become its setup clauses, and DROP statements after it its finish clauses.
    /// </summary>
    internal static bool TryParse<T>(string sql, string format, Func<string, T?> read, out T result, out string errorMessage)
        where T : SqlBreakdownBase
    {
        result = null!;
        errorMessage = $"Could not parse the SQLite statement. Expected one: {format}";
        if (string.IsNullOrWhiteSpace(sql)) return false;

        try
        {
            var statements = ScriptSplitter.Split(sql);
            var main = statements.FindLastIndex(statement => SqliteText.FirstWord(statement) != "DROP");
            if (main < 0 || !statements.Take(main).All(IsSetup) || read(SqliteText.QuoteNames(statements[main])) is not { } parsed) return false;

            parsed.SetupClauses = statements.GetRange(0, main).ConvertAll(Terminated);
            parsed.FinishClauses = new ArrayList(statements.Skip(main + 1).ToList());
            parsed.RawSql = sql.Trim();
            result = parsed;
            errorMessage = string.Empty;
            return true;
        }
        catch (RegexMatchTimeoutException ex)
        {
            errorMessage = $"Reading the statement took too long: {ex.Message}";
            return false;
        }
    }

    /// <summary>A clause holding <paramref name="text"/>, with the comments in it as its comment.</summary>
    internal static SqlClause Clause(string text)
    {
        var clause = new SqlClause();
        Parser.PopulateClauseWithComments(text, clause);
        return clause;
    }

    /// <summary>Appends a keyword, then the clause's comment and text indented below it; nothing for an empty clause.</summary>
    internal static void AppendSection(StringBuilder sb, string keyword, ISqlClause clause)
    {
        if (string.IsNullOrWhiteSpace(clause.Clause)) return;

        sb.AppendLine($"{keyword} ");
        if (!string.IsNullOrWhiteSpace(clause.Comment)) sb.AppendLine(SqlUtils.IndentBlock(clause.Comment, Indent));
        sb.AppendLine(SqlUtils.IndentBlock(clause.Clause, Indent));
    }

    /// <summary>
    /// The statement with a semicolon at its end, on a line of its own when the statement ends with a <c>--</c> comment.
    /// </summary>
    internal static string Terminated(string sql)
    {
        if (IsTerminated(sql)) return sql;

        var terminated = $"{sql};";
        return IsTerminated(terminated) ? terminated : $"{sql}{Environment.NewLine};";
    }

    private static bool IsTerminated(string sql) => SqliteText.Tokenize(sql) is [.., { Kind: SqliteTokenKind.Semicolon }];

    private static bool IsSetup(string statement) => SqliteText.FirstWord(statement) is "CREATE" or "PRAGMA";
}
