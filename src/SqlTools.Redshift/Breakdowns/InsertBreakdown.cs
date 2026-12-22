using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift INSERT breakdown (#182): <c>INSERT INTO table [(columns)]</c> with rows of VALUES, with
/// DEFAULT VALUES, or with the query that gives them. Redshift has no RETURNING and no ON CONFLICT, so a statement with
/// either isn't read.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    public InsertBreakdown() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InsertBreakdown"/> class.
    /// </summary>
    /// <param name="tableName">The table name.</param>
    /// <param name="insertIntoClause">The column list; empty for none.</param>
    /// <param name="valuesClause">The first row's values, without their brackets.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause) : base()
    {
        RedshiftParsing.Fill(TableName, tableName);
        RedshiftParsing.Fill(InsertIntoClause, insertIntoClause);
        RedshiftParsing.Fill(ValuesClause, valuesClause);
    }

    /// <summary>
    /// Gets or sets the values of the rows after the first, which is in <c>ValuesClause</c>, each without its brackets.
    /// </summary>
    public List<string> AdditionalRows { get; set; } = [];

    /// <summary>
    /// Gets or sets the query whose rows are inserted, as written. It takes the place of VALUES when it's set.
    /// </summary>
    public SqlClause SourceQuery { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether one row of the columns' defaults is inserted, with <c>DEFAULT VALUES</c>.
    /// It takes the place of VALUES and of the query.
    /// </summary>
    public bool IsDefaultValues { get; set; }

    /// <summary>
    /// Gets the INSERT statement.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var columns = RedshiftParsing.IsUsed(InsertIntoClause) ? $" ({InsertIntoClause.Clause})" : string.Empty;
        RedshiftParsing.Append(sb, "INSERT INTO", new SqlClause
        {
            Clause = TableName.Clause + columns,
            Comment = RedshiftParsing.Comments(TableName.Comment, InsertIntoClause.Comment)
        });

        if (IsDefaultValues)
        {
            return sb.AppendLine("DEFAULT VALUES").ToString();
        }

        if (RedshiftParsing.IsUsed(SourceQuery))
        {
            RedshiftParsing.Append(sb, string.Empty, SourceQuery);
            return sb.ToString();
        }

        var rows = AdditionalRows.Prepend(ValuesClause.Clause).Select(row => $"({row})");
        RedshiftParsing.Append(sb, "VALUES", new SqlClause { Clause = string.Join(",\n", rows), Comment = ValuesClause.Comment });
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (InsertBreakdown)base.Clone();
        clone.AdditionalRows = [.. AdditionalRows];
        clone.SourceQuery = RedshiftParsing.Copy(SourceQuery);
        clone.TableName = RedshiftParsing.Copy(TableName);
        clone.InsertIntoClause = RedshiftParsing.Copy(InsertIntoClause);
        clone.ValuesClause = RedshiftParsing.Copy(ValuesClause);
        return clone;
    }

    /// <summary>
    /// Parses a Redshift INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql) => RedshiftParsing.Parse<InsertBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift INSERT statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<InsertBreakdown>(
            sql, "INSERT INTO table [(columns)] VALUES (values), DEFAULT VALUES or a query", Read, out result, out errorMessage);

    private static InsertBreakdown? Read(string statement)
    {
        if (InsertText.Split(statement) is not { } parts) return null;

        var insert = new InsertBreakdown();
        RedshiftParsing.Fill(insert.TableName, parts.Table, parts.Lead + parts.Table);
        RedshiftParsing.Fill(insert.InsertIntoClause, parts.Columns, parts.AfterTable);
        if (parts.IsDefaultValues)
        {
            insert.IsDefaultValues = true;
            return insert;
        }

        if (parts.Rows.Count == 0)
        {
            insert.SourceQuery.Clause = parts.Source;
            return insert;
        }

        // Every row's comments go to the clause.
        RedshiftParsing.Fill(insert.ValuesClause, parts.Rows[0], parts.Source);
        insert.AdditionalRows = parts.Rows.Skip(1).Select(row => RedshiftText.WithoutComments(row, out _)).ToList();
        return insert;
    }
}
