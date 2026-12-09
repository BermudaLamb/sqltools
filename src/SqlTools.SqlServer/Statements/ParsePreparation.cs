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
