using SqlTools.SqlBreakdown.Utilities;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace SqlTools.Statements.SqlServer;

/// <summary>
/// Shared parse-prelude scaffolding for <c>TryParse</c> implementations on
/// dialect-specific breakdown classes (Insert/Update/Delete/Procedure).
/// Each breakdown's prelude was historically 17–30 lines of identical code:
/// null check, comment-preserving normalize, statement-prefix regex check,
/// then setup/finish clause extraction. This helper performs all of it.
/// </summary>
public static class ParsePreparation
{
    /// <summary>
    /// Runs the standard <c>TryParse</c> prelude:
    /// validates that <paramref name="sql"/> is non-empty, normalizes it with
    /// <see cref="StatementParser.NormalizeSqlPreservingComments"/>, requires the
    /// trimmed statement to match <paramref name="prefixRegex"/>, and pulls out
    /// the setup/finish clauses.
    /// </summary>
    /// <param name="sql">The raw SQL being parsed.</param>
    /// <param name="parser">The dialect's <see cref="StatementParser"/> (or subclass).</param>
    /// <param name="prefixRegex">A regex anchored at the start that the trimmed SQL must match (e.g. <c>@"^\s*INSERT\s+INTO\b"</c>).</param>
    /// <param name="prefixDescription">Human-readable name of the expected prefix used in the error message (e.g. <c>"INSERT INTO"</c>).</param>
    /// <param name="normalizedSql">On success, the SQL with comments preserved and setup/finish clauses removed.</param>
    /// <param name="setupClauses">On success, the list of setup-clause strings extracted from the front of the SQL.</param>
    /// <param name="finishClauses">On success, the finish clauses extracted from the back of the SQL.</param>
    /// <param name="errorMessage">On failure, a human-readable explanation suitable for surfacing through the caller's <c>out string errorMessage</c>.</param>
    /// <returns><c>true</c> if the prelude completed and <paramref name="normalizedSql"/> is ready for dialect-specific matching; <c>false</c> otherwise.</returns>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "This helper consolidates the identical TryParse prelude shared across the dialect breakdown classes. The parameter count reflects the prelude's inputs (sql, parser, prefix regex/description) plus its four out results (normalizedSql, setupClauses, finishClauses, errorMessage) mirroring the caller's out-parameter contract; collapsing them into a result struct would obscure the drop-in TryParse signature it replaces.")]
    public static bool TryRunPrelude(
        string sql,
        StatementParser parser,
        string prefixRegex,
        string prefixDescription,
        out string normalizedSql,
        out List<string> setupClauses,
        out ArrayList finishClauses,
        out string errorMessage)
    {
        normalizedSql = null!;
        setupClauses = null!;
        finishClauses = null!;
        errorMessage = null!;

        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        normalizedSql = parser.NormalizeSqlPreservingComments(sql);

        if (!Regex.IsMatch(normalizedSql.TrimStart(), prefixRegex, RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout))
        {
            errorMessage = $"SQL statement must start with {prefixDescription}.";
            return false;
        }

        setupClauses = [];
        normalizedSql = parser.ExtractSetupClauses(normalizedSql, setupClauses);

        finishClauses = [];
        normalizedSql = parser.ExtractFinishClauses(normalizedSql, finishClauses);

        // #142: a statement's own closing semicolon isn't part of its last clause.
        normalizedSql = TopLevelSql.TrimTrailingSemicolons(normalizedSql);

        return true;
    }

    /// <summary>
    /// Splits <c>UPDATE table SET assignments [FROM tables] [WHERE condition]</c> at its own,
    /// top-level keywords, so a FROM or WHERE in a subquery stays in its clause (#142).
    /// Shared by the SQL Server and Snowflake UPDATE breakdowns.
    /// </summary>
    /// <param name="sql">The SQL passed through <see cref="TryRunPrelude"/>.</param>
    /// <param name="tableName">On success, the table being updated.</param>
    /// <param name="setClause">On success, the assignments.</param>
    /// <param name="fromClause">On success, the FROM clause, or empty.</param>
    /// <param name="whereClause">On success, the WHERE condition, or empty.</param>
    /// <param name="errorMessage">On failure, a human-readable parse-error message.</param>
    /// <returns><c>true</c> if the statement has a table and a SET clause.</returns>
    public static bool TrySplitUpdateSql(string sql, out string tableName, out string setClause, out string fromClause, out string whereClause, out string errorMessage)
    {
        tableName = setClause = fromClause = whereClause = string.Empty;
        errorMessage = null!;

        int update = TopLevelSql.IndexOfKeyword(sql, "UPDATE");
        int set = update < 0 ? -1 : TopLevelSql.IndexOfKeyword(sql, "SET", update + "UPDATE".Length);
        string table = set < 0 ? string.Empty : sql[(update + "UPDATE".Length)..set].Trim();
        if (table.Length == 0 || table.Any(char.IsWhiteSpace))
        {
            errorMessage = "Could not parse UPDATE statement. Expected format: UPDATE table SET column=value [FROM table] [WHERE condition]";
            return false;
        }

        int setStart = set + "SET".Length;
        int where = TopLevelSql.IndexOfKeyword(sql, "WHERE", setStart);
        int from = TopLevelSql.IndexOfKeyword(sql, "FROM", setStart);
        if (where >= 0 && from > where)
        {
            from = -1;
        }

        int whereStart = where < 0 ? sql.Length : where;
        tableName = table;
        setClause = sql[setStart..(from < 0 ? whereStart : from)].Trim();
        fromClause = from < 0 ? string.Empty : sql[(from + "FROM".Length)..whereStart].Trim();
        whereClause = where < 0 ? string.Empty : sql[(where + "WHERE".Length)..].Trim();
        return true;
    }

    /// <summary>
    /// Splits SQL Server's <c>DELETE [target] FROM tables [WHERE condition]</c> at its own,
    /// top-level keywords, so a FROM in a WHERE subquery stays in the WHERE (#142). The table
    /// list starts at the last top-level FROM before the WHERE, so
    /// <c>DELETE FROM a FROM a JOIN b</c> keeps <c>FROM a</c> as its target.
    /// </summary>
    /// <param name="sql">The SQL passed through <see cref="TryRunPrelude"/>.</param>
    /// <param name="deleteClause">On success, the text between DELETE and the table list, or empty.</param>
    /// <param name="fromClause">On success, the table list.</param>
    /// <param name="whereClause">On success, the WHERE condition, or empty.</param>
    /// <param name="errorMessage">On failure, a human-readable parse-error message.</param>
    /// <returns><c>true</c> if the statement has a FROM.</returns>
    public static bool TrySplitDeleteSql(string sql, out string deleteClause, out string fromClause, out string whereClause, out string errorMessage)
    {
        deleteClause = fromClause = whereClause = string.Empty;
        errorMessage = null!;

        int delete = TopLevelSql.IndexOfKeyword(sql, "DELETE");
        int afterDelete = delete + "DELETE".Length;
        int from = delete < 0 ? -1 : TopLevelSql.IndexOfKeyword(sql, "FROM", afterDelete);
        if (from < 0)
        {
            errorMessage = "Could not parse DELETE statement. Expected format: DELETE [alias] FROM table [WHERE condition]";
            return false;
        }

        int where = TopLevelSql.IndexOfKeyword(sql, "WHERE", from + "FROM".Length);
        int whereStart = where < 0 ? sql.Length : where;
        for (int next = TopLevelSql.IndexOfKeyword(sql, "FROM", from + "FROM".Length);
             next >= 0 && next < whereStart;
             next = TopLevelSql.IndexOfKeyword(sql, "FROM", next + "FROM".Length))
        {
            from = next;
        }

        deleteClause = sql[afterDelete..from].Trim();
        fromClause = sql[(from + "FROM".Length)..whereStart].Trim();
        whereClause = where < 0 ? string.Empty : sql[(where + "WHERE".Length)..].Trim();
        return true;
    }

    /// <summary>
    /// Runs the shared INSERT-statement match used by SqlServer / Snowflake (and any future
    /// dialect that accepts the same <c>INSERT INTO table (cols) VALUES (vals)</c> grammar).
    /// </summary>
    /// <param name="sql">The SQL passed through <see cref="TryRunPrelude"/>.</param>
    /// <param name="tableName">On success, the matched table name (trimmed).</param>
    /// <param name="columnsClause">On success, the matched column list (trimmed).</param>
    /// <param name="valuesClause">On success, the matched values list (trimmed).</param>
    /// <param name="errorMessage">On failure, a human-readable parse-error message.</param>
    /// <returns><c>true</c> if the regex matched and the three groups are populated; <c>false</c> otherwise.</returns>
    public static bool TryMatchInsertSql(string sql, out string tableName, out string columnsClause, out string valuesClause, out string errorMessage)
    {
        tableName = null!;
        columnsClause = null!;
        valuesClause = null!;
        errorMessage = null!;

        var insertMatch = Regex.Match(sql,
            @"INSERT\s+INTO\s+([^\(\s]+)\s*\(([^\)]*)\)\s*VALUES\s*\(([^\)]*)\)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline, RegexDefaults.MatchTimeout);

        if (!insertMatch.Success)
        {
            errorMessage = "Could not parse INSERT statement. Expected format: INSERT INTO table (columns) VALUES (values)";
            return false;
        }

        tableName = insertMatch.Groups[1].Value.Trim();
        columnsClause = insertMatch.Groups[2].Value.Trim();
        valuesClause = insertMatch.Groups[3].Value.Trim();
        return true;
    }
}
