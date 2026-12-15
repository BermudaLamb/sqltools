using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;
using SqlClauses = SqlTools.SqlBreakdown.Classes.SqlClauses;

namespace SqlTools.Statements.MariaDb;

/// <summary>
/// Provides MariaDB-specific SQL parsing utilities (#179), for MariaDB 10.6 and later. It reads text as
/// <see cref="SqlTools.Statements.MySql.StatementParser"/> does, and takes a <c>/*M! ... */</c> comment, which only
/// MariaDB runs, as code too.
/// </summary>
public class StatementParser : MySqlStatementParser
{
    // CREATE [OR REPLACE] [DEFINER = user] PROCEDURE and the other stored programs.
    private static readonly Regex StoredProgram = new(
        @"^\s*CREATE\s+(?:OR\s+REPLACE\s+)?(?:DEFINER\s*=\s*\S+\s+)?(?:AGGREGATE\s+)?(?:PROCEDURE|FUNCTION|TRIGGER|EVENT)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

    /// <summary>
    /// MariaDB strings have backslash escapes, as in <c>'it\'s'</c>.
    /// </summary>
    protected override bool HasBackslashEscapes => true;

    internal override bool ReadsMariaDbComments => true;

    /// <summary>
    /// Takes off what comes before the SELECT. <c>SET STATEMENT ... FOR</c> is taken whole, up to its FOR, and a
    /// stored program is left as it is: a SELECT in its body isn't the query.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="setupClauses">Where the setup statements go.</param>
    /// <returns>The SQL from its query on.</returns>
    public override string ExtractSetupClauses(string sql, List<string> setupClauses)
    {
        ArgumentNullException.ThrowIfNull(setupClauses);
        if (MariaDbText.TrySplitSetStatement(sql, out var settings, out var statement))
        {
            setupClauses.Add($"SET STATEMENT {settings} FOR");
            return statement;
        }

        return StoredProgram.IsMatch(sql) ? sql : base.ExtractSetupClauses(sql, setupClauses);
    }

    /// <summary>
    /// Reads a SELECT's clauses. A query that starts with a bracket, such as <c>(SELECT ...) UNION SELECT ...</c>,
    /// isn't read, rather than read without its first part.
    /// </summary>
    /// <param name="sql">The SELECT statement, or its main query after WITH.</param>
    /// <param name="clauses">The clauses, when it's read.</param>
    /// <param name="errorMessage">Why it isn't read.</param>
    /// <returns>True when the statement is read.</returns>
    public override bool TryParseSelectStatement(string sql, out SqlClauses? clauses, out string errorMessage)
    {
        var tokens = MySqlText.Tokenize(sql);
        if (tokens.Count == 0 || tokens[0].Kind != MySqlTokenKind.Open)
        {
            return base.TryParseSelectStatement(sql, out clauses, out errorMessage);
        }

        clauses = null;
        errorMessage = "A query that starts with a bracket isn't read.";
        return false;
    }
}
