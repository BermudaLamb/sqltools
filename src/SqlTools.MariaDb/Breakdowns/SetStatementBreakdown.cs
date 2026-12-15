using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.MariaDb;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents MariaDB's <c>SET STATEMENT variable = value[, ...] FOR statement</c> (#179), which sets variables for one
/// statement only. The statement after FOR is broken down by <see cref="StatementBreakdown"/>.
/// </summary>
public class SetStatementBreakdown : SqlBreakdownBase
{
    /// <summary>
    /// Gets or sets the settings, such as <c>max_statement_time = 1</c>, kept as text.
    /// </summary>
    public string Settings { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the statement the settings are for.
    /// </summary>
    public ISqlBreakdown Statement { get; set; } = new RawSqlBreakdown();

    /// <summary>
    /// Gets the SET STATEMENT, with its statement from the next line on.
    /// </summary>
    /// <returns>The SQL.</returns>
    protected override string GetSqlBreakdown()
        => $"SET STATEMENT {Settings} FOR{Environment.NewLine}{Statement.GetSql(includeSetupFinish: false)}";

    /// <summary>
    /// Creates a deep clone, its statement cloned too.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (SetStatementBreakdown)base.Clone();
        clone.Statement = (ISqlBreakdown)Statement.Clone();
        return clone;
    }

    /// <summary>
    /// Parses a SET STATEMENT.
    /// </summary>
    /// <param name="sql">The SQL to parse.</param>
    /// <returns>The breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL isn't a SET STATEMENT.</exception>
    public static SetStatementBreakdown Parse(string sql)
        => MySqlParsing.Parse<SetStatementBreakdown>(sql, "SET STATEMENT", TryParse);

    /// <summary>
    /// Attempts to parse a SET STATEMENT.
    /// </summary>
    /// <param name="sql">The SQL to parse.</param>
    /// <param name="result">The breakdown, or null when it isn't parsed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out SetStatementBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SET STATEMENT.
    /// </summary>
    /// <param name="sql">The SQL to parse.</param>
    /// <param name="result">The breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out SetStatementBreakdown result, out string errorMessage)
    {
        result = null!;
        errorMessage = "Could not parse SET STATEMENT. Expected format: SET STATEMENT variable = value[, variable = value] FOR statement";
        if (string.IsNullOrWhiteSpace(sql) || !MariaDbText.TrySplitSetStatement(sql, out var settings, out var statement))
        {
            return false;
        }

        result = new SetStatementBreakdown { Settings = settings, Statement = StatementBreakdown.Parse(statement), RawSql = sql.Trim() };
        errorMessage = null!;
        return true;
    }
}
