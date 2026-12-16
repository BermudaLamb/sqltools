using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.BigQuery;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Represents a BigQuery INSERT breakdown (#181): <c>INSERT [INTO] table [(columns)]</c> with rows of VALUES, or with
/// the query that gives them.
/// </summary>
public class InsertBreakdown : SqlServerInsertBreakdown
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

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
        BigQueryParsing.Fill(TableName, tableName);
        BigQueryParsing.Fill(InsertIntoClause, insertIntoClause);
        BigQueryParsing.Fill(ValuesClause, valuesClause);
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
    /// Gets the INSERT statement.
    /// </summary>
    /// <returns>The INSERT SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        var columns = string.IsNullOrWhiteSpace(InsertIntoClause.Clause) ? string.Empty : $" ({InsertIntoClause.Clause})";
        BigQueryParsing.Append(sb, "INSERT INTO", new SqlClause
        {
            Clause = TableName.Clause + columns,
            Comment = BigQueryParsing.Comments(TableName.Comment, InsertIntoClause.Comment)
        });

        if (!string.IsNullOrWhiteSpace(SourceQuery.Clause))
        {
            BigQueryParsing.Append(sb, string.Empty, SourceQuery);
            return sb.ToString();
        }

        var rows = AdditionalRows.Prepend(ValuesClause.Clause).Select(row => $"({row})");
        BigQueryParsing.Append(sb, "VALUES", new SqlClause { Clause = string.Join(",\n", rows), Comment = ValuesClause.Comment });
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
        clone.SourceQuery = BigQueryParsing.Copy(SourceQuery);
        clone.TableName = BigQueryParsing.Copy(TableName);
        clone.InsertIntoClause = BigQueryParsing.Copy(InsertIntoClause);
        clone.ValuesClause = BigQueryParsing.Copy(ValuesClause);
        return clone;
    }

    /// <summary>
    /// Parses a BigQuery INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql) => BigQueryParsing.Parse<InsertBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BigQuery INSERT statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a BigQuery INSERT statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => BigQueryParsing.TryParse<InsertBreakdown>(
            sql, "INSERT [INTO] table [(columns)] VALUES (values) or a query", Read, out result, out errorMessage);

    private static InsertBreakdown? Read(string statement)
    {
        if (InsertText.Split(statement) is not { } parts) return null;

        var insert = new InsertBreakdown();
        BigQueryParsing.Fill(insert.TableName, parts.Table, parts.Lead + parts.Table);
        BigQueryParsing.Fill(insert.InsertIntoClause, parts.Columns, parts.AfterTable);
        if (parts.Rows.Count == 0)
        {
            insert.SourceQuery.Clause = parts.Source;
            return insert;
        }

        // Every row's comments go to the clause.
        BigQueryParsing.Fill(insert.ValuesClause, parts.Rows[0], parts.Source);
        insert.AdditionalRows = parts.Rows.Skip(1).Select(row => BigQueryText.WithoutComments(row, out _)).ToList();
        return insert;
    }
}
