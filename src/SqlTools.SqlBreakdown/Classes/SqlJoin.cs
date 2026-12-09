namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Represents a SQL JOIN clause with table information and join conditions.
/// </summary>
public class SqlJoin
{
    private readonly string _joinOn;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlJoin"/> class.
    /// </summary>
    /// <param name="tableExpression">The table expression.</param>
    /// <param name="tableAlias">The table alias.</param>
    /// <param name="table1Column">The column from the first table.</param>
    /// <param name="table2Column">The column from the second table.</param>
    public SqlJoin(string tableExpression, string tableAlias, string table1Column, string table2Column)
    {
        TableExpression = tableExpression;
        TableAlias = tableAlias;
        _joinOn = $"{{0}}.{table1Column} = {{1}}.{table2Column}";
    }

    /// <summary>
    /// Gets the table expression.
    /// </summary>
    public string TableExpression { get; }

    /// <summary>
    /// Gets the table alias.
    /// </summary>
    public string TableAlias { get; }

    /// <summary>
    /// Gets the JOIN ON clause formatted with the table aliases.
    /// </summary>
    /// <param name="table1Alias">The alias of the first table.</param>
    /// <returns>The formatted JOIN ON clause.</returns>
    public string GetJoinOn(string table1Alias)
        => string.Format(_joinOn, table1Alias, TableAlias);
}

