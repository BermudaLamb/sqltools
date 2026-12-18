using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using MySqlStatementParser = SqlTools.Statements.MySql.StatementParser;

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
        var code = TakeLeadingComments(sql, out var comment);
        if (MariaDbText.TrySplitSetStatement(code, out var settings, out var statement))
        {
            // #257: a comment above it stays there.
            var above = comment is null ? string.Empty : $"{comment}\n";
            setupClauses.Add($"{above}SET STATEMENT {settings} FOR");
            return statement;
        }

        return base.ExtractSetupClauses(sql, setupClauses);
    }

    /// <inheritdoc/>
    protected override bool IsWholeStatement(string sql) => StoredProgram.IsMatch(sql);
}
