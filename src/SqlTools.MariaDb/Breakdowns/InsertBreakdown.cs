using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.Statements.MariaDb;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB INSERT or REPLACE breakdown (#179): <c>INSERT [IGNORE] [INTO] table [(columns)] VALUES (row)[, (row) ...]
/// [ON DUPLICATE KEY UPDATE assignments] [RETURNING expressions]</c>, or REPLACE, which has no ON DUPLICATE KEY UPDATE.
/// An assignment takes the new row's value with <c>VALUES(column)</c> or <c>VALUE(column)</c>: MariaDB has no row alias.
/// </summary>
public class InsertBreakdown : MySql.InsertBreakdown
{
    private const string InsertVerb = "INSERT";
    private const string ReplaceVerb = "REPLACE";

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
    public InsertBreakdown(string tableName, string insertIntoClause, string valuesClause) : base()
    {
        MariaDbParsing.Fill(TableName, tableName);
        MariaDbParsing.Fill(InsertIntoClause, insertIntoClause);
        MariaDbParsing.Fill(ValuesClause, valuesClause);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the statement is a REPLACE.
    /// </summary>
    public bool IsReplace { get; set; }

    /// <summary>
    /// Gets or sets the expressions of RETURNING, kept as text; empty for none.
    /// </summary>
    public SqlClause ReturningClause { get; set; } = new();

    /// <summary>
    /// Gets the INSERT or REPLACE for MariaDB, with its RETURNING last.
    /// </summary>
    /// <returns>The statement.</returns>
    protected override string GetSqlBreakdown()
    {
        // MySQL's starts with INSERT.
        var sql = base.GetSqlBreakdown();
        return MariaDbParsing.WithReturning(IsReplace ? $"{ReplaceVerb}{sql[InsertVerb.Length..]}" : sql, ReturningClause);
    }

    /// <summary>
    /// Parses a MariaDB INSERT or REPLACE statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>An InsertBreakdown object representing the parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static new InsertBreakdown Parse(string sql) => MySqlParsing.Parse<InsertBreakdown>(sql, "INSERT statement", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB INSERT or REPLACE statement into an InsertBreakdown object.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB INSERT or REPLACE statement into an InsertBreakdown object. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">When this method returns, contains the parsed InsertBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out InsertBreakdown result, out string errorMessage)
        => MariaDbParsing.TryRead<InsertBreakdown>(sql, VerbOf(sql), Read, out result, out errorMessage);

    private static string VerbOf(string sql)
    {
        var isReplace = !string.IsNullOrWhiteSpace(sql) && string.Equals(MySqlText.FirstWord(sql), ReplaceVerb, StringComparison.Ordinal);
        return isReplace ? ReplaceVerb : InsertVerb;
    }

    private static bool Read(string sql, out InsertBreakdown? result, out string errorMessage)
    {
        result = null;
        errorMessage = "Could not parse INSERT or REPLACE statement. Expected format: INSERT [IGNORE] [INTO] table [(columns)] VALUES (values)[, (values)] [ON DUPLICATE KEY UPDATE ...] [RETURNING ...]";
        var verb = VerbOf(sql);
        var isReplace = string.Equals(verb, ReplaceVerb, StringComparison.Ordinal);
        if (!MariaDbText.TrySplitReturning(sql, out var statement, out var returning)
            || !DmlText.TrySplitInsert(statement, out var parts, out _, verb)
            || parts is null
            || (isReplace && parts.OnDuplicateKeyUpdate.Length > 0))
        {
            return false;
        }

        result = new InsertBreakdown(parts.Table, parts.Columns, parts.Rows[0]) { Modifiers = parts.Modifiers, IsReplace = isReplace };
        result.AdditionalRows.AddRange(parts.Rows.Skip(1).Select(row => MariaDbParsing.Parser.RemoveSqlComments(row).Trim()));
        MariaDbParsing.Fill(result.OnDuplicateKeyUpdateClause, parts.OnDuplicateKeyUpdate);
        MariaDbParsing.Fill(result.ReturningClause, returning);
        return true;
    }
}
