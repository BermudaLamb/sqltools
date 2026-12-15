using SqlTools.Breakdowns.MySql;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.MariaDb;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Represents a MariaDB compound statement (#179): <c>[label:] BEGIN [NOT ATOMIC] statements END [label]</c>. Outside a
/// stored program it's written <c>BEGIN NOT ATOMIC</c>, since BEGIN alone starts a transaction there. Each statement of
/// its body is broken down by <see cref="StatementBreakdown"/>; a DECLARE, a SET, an IF or a loop is kept as its text.
/// </summary>
public class BlockBreakdown : MySql.BlockBreakdown
{
    /// <summary>
    /// Gets or sets a value indicating whether the block starts with <c>BEGIN NOT ATOMIC</c>, as an anonymous block does.
    /// </summary>
    public bool IsNotAtomic { get; set; }

    internal override string Opening => IsNotAtomic ? "BEGIN NOT ATOMIC" : "BEGIN";

    internal override bool HasCode(string text) => MySqlText.HasCode(text, mariaDb: true);

    internal override ISqlBreakdown ParseStatement(string statement) => StatementBreakdown.Parse(statement);

    /// <summary>
    /// Parses a MariaDB compound statement into a BlockBreakdown object.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <returns>A BlockBreakdown object representing the parsed block.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static new BlockBreakdown Parse(string sql) => MySqlParsing.Parse<BlockBreakdown>(sql, "block", TryParse);

    /// <summary>
    /// Attempts to parse a MariaDB compound statement into a BlockBreakdown object.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">When this method returns, contains the parsed BlockBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MariaDB compound statement into a BlockBreakdown object. What follows the END that closes
    /// it, such as its label or a semicolon, is left out.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">When this method returns, contains the parsed BlockBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
    {
        var block = MariaDbText.WithoutNotAtomic(sql, out var isNotAtomic);
        if (!TryRead<BlockBreakdown>(block, out result, out errorMessage))
        {
            return false;
        }

        result.IsNotAtomic = isNotAtomic;
        result.RawSql = sql.Trim();
        return true;
    }
}
