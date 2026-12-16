using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;
using SqlServerInsertBreakdown = SqlTools.Breakdowns.SqlServer.InsertBreakdown;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL INSERT breakdown (#178): <c>INSERT [IGNORE] [INTO] table [(columns)] VALUES (row)[, (row) ...]
/// [ON DUPLICATE KEY UPDATE assignments]</c>. The first row is in <see cref="SqlTools.Breakdowns.SqlServer.InsertBreakdown.ValuesClause"/>
/// and any more in <see cref="AdditionalRows"/>. <c>INSERT ... SELECT</c>, <c>INSERT ... SET</c> and
/// <c>REPLACE</c> aren't read by it.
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
    /// <param name="valuesClause">The values of the first row.</param>
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause)
        : base()
    {
        MySqlParsing.Fill(TableName, tableName);
        MySqlParsing.Fill(InsertIntoClause, insertIntoClause);
        MySqlParsing.Fill(ValuesClause, valuesClause);
    }

    /// <summary>
    /// Gets or sets the modifiers written after INSERT, such as <c>IGNORE</c> or <c>LOW_PRIORITY IGNORE</c>; empty for none.
    /// </summary>
    public string Modifiers { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the values of the rows after the first, each without its brackets.
    /// </summary>
    public List<string> AdditionalRows { get; set; } = [];

    /// <summary>
    /// Gets or sets the assignments of <c>ON DUPLICATE KEY UPDATE</c>, kept as text; empty for none.
    /// </summary>
    public SqlClause OnDuplicateKeyUpdateClause { get; set; } = new();

    /// <summary>
    /// Gets a value indicating whether the INSERT has an <c>ON DUPLICATE KEY UPDATE</c> clause.
    /// </summary>
    public bool IsUsingOnDuplicateKeyUpdate => !string.IsNullOrWhiteSpace(OnDuplicateKeyUpdateClause.Clause);

    /// <summary>
    /// Gets the INSERT for MySQL: the modifiers, the column list when there is one, every row, and
    /// <c>ON DUPLICATE KEY UPDATE</c>.
    /// </summary>
    /// <returns>The INSERT statement.</returns>
    protected override string GetSqlBreakdown()
    {
        var rows = AdditionalRows.Prepend(ValuesClause.Clause ?? string.Empty).Select(row => $"({row})");
        var target = string.IsNullOrWhiteSpace(InsertIntoClause.Clause)
            ? TableName.Clause
            : $"{TableName.Clause} ({InsertIntoClause.Clause})";

        var sb = new StringBuilder();
        sb.AppendLine(string.IsNullOrWhiteSpace(Modifiers) ? "INSERT INTO " : $"INSERT {Modifiers} INTO ");
        sb.AppendLine($"     {target}");
        sb.AppendLine($"     VALUES {string.Join(", ", rows)}");
        if (IsUsingOnDuplicateKeyUpdate)
        {
            sb.AppendLine("ON DUPLICATE KEY UPDATE ");
            sb.AppendLine(SqlUtils.IndentBlock(OnDuplicateKeyUpdateClause.Clause, "     ", TextRules));
        }

        return sb.ToString();
    }

    #region Parse Methods

    /// <summary>
    /// Parses a MySQL INSERT statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <returns>An InsertBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql)
        => MySqlParsing.Parse<InsertBreakdown>(sql, "INSERT statement", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL INSERT statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL INSERT statement into an InsertBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The INSERT statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => MySqlParsing.TryParse<InsertBreakdown>(sql, "INSERT", Read, out result, out errorMessage);

    private static bool Read(string sql, out InsertBreakdown? result, out string errorMessage)
    {
        result = null;
        if (!DmlText.TrySplitInsert(sql, out var parts, out errorMessage) || parts is null)
        {
            return false;
        }

        result = new InsertBreakdown(parts.Table, parts.Columns, parts.Rows[0])
        {
            Modifiers = parts.Modifiers,
            AdditionalRows = parts.Rows.Skip(1).Select(MySqlParsing.WithoutComments).ToList(),
        };
        MySqlParsing.Fill(result.OnDuplicateKeyUpdateClause, parts.OnDuplicateKeyUpdate);
        return true;
    }

    #endregion
}
