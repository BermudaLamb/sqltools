using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Represents a MySQL compound statement (#178): <c>[label:] BEGIN statements END [label]</c>, as in the body of a
/// stored procedure, function, trigger or event. Each statement of its body is broken down by
/// <see cref="StatementBreakdown"/>, so a SELECT, INSERT, UPDATE, DELETE, CALL or nested block is one, and anything
/// else (a DECLARE, a SET, an IF, a loop) is kept as its text.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    private const string Indent = "     ";

    /// <summary>
    /// Gets or sets the block's label, written <c>label: BEGIN ... END label</c>; null when it has none.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Gets or sets the statements of the block's body, in order, without the semicolons that end them.
    /// DECLAREs come first in MySQL, and are kept as text.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets the block as a string: each statement on its own lines, indented and ending with a semicolon.
    /// </summary>
    /// <returns>The block, ending with <c>END</c>, or <c>END label</c>; a script adds its delimiter.</returns>
    protected override string GetSqlBreakdown()
    {
        var labelled = !string.IsNullOrWhiteSpace(Label);
        var sb = new StringBuilder();
        sb.AppendLine(labelled ? $"{Label}: {Opening}" : Opening);
        foreach (var statement in Statements)
        {
            var text = statement.GetSql(includeSetupFinish: false).Trim();
            var ended = !HasCode(text) || text.EndsWith(';') ? text : $"{text};";
            sb.AppendLine(SqlUtils.IndentBlock(ended, Indent, TextRules));
        }

        sb.AppendLine(labelled ? $"END {Label}" : "END");
        return sb.ToString();
    }

    // What another dialect reads or writes differently (#179): the words that open the block, whether text is more
    // than comments, and the breakdown of one statement of the body.
    internal virtual string Opening => "BEGIN";

    internal virtual bool HasCode(string text) => MySqlText.HasCode(text);

    internal virtual ISqlBreakdown ParseStatement(string statement) => StatementBreakdown.Parse(statement);

    /// <summary>
    /// Creates a deep clone of this block, its statements cloned too.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (BlockBreakdown)base.Clone();
        clone.Statements = Statements.ConvertAll(statement => (ISqlBreakdown)statement.Clone());
        return clone;
    }

    #region Parse Methods

    /// <summary>
    /// Parses a MySQL compound statement into a BlockBreakdown object.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <returns>A BlockBreakdown object representing the parsed block.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql)
        => MySqlParsing.Parse<BlockBreakdown>(sql, "block", TryParse);

    /// <summary>
    /// Attempts to parse a MySQL compound statement into a BlockBreakdown object.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">When this method returns, contains the parsed BlockBreakdown if successful, or null if parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result)
        => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a MySQL compound statement into a BlockBreakdown object. What follows the END that closes
    /// it, such as its label or a semicolon, is left out.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">When this method returns, contains the parsed BlockBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
        => TryRead(sql, out result, out errorMessage);

    /// <summary>Reads a block into a new <typeparamref name="T"/>, which breaks down the statements of its body.</summary>
    internal static bool TryRead<T>(string sql, out T result, out string errorMessage)
        where T : BlockBreakdown, new()
    {
        result = null!;
        errorMessage = null!;
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        var tokens = MySqlText.Tokenize(sql);
        var begin = tokens.Count > 0 && tokens[0].Kind == MySqlTokenKind.Label ? 1 : 0;
        if (begin >= tokens.Count || !tokens[begin].Is("BEGIN"))
        {
            errorMessage = "A block must start with BEGIN, or a label and BEGIN.";
            return false;
        }

        var (end, statementEnds) = ReadBody(tokens, begin);
        if (end < 0)
        {
            errorMessage = "Could not find the END that closes the block's BEGIN.";
            return false;
        }

        result = new T
        {
            Label = begin == 1 ? tokens[0].Text : null,
            RawSql = sql.Trim()
        };
        result.Statements = ReadStatements(result, sql[tokens[begin].End..tokens[end].Start], statementEnds.ConvertAll(at => at - tokens[begin].End));
        return true;
    }

    #endregion

    // The token of the END that closes the BEGIN at token begin, or -1; and the semicolons directly in the block.
    private static (int End, List<int> StatementEnds) ReadBody(List<MySqlToken> tokens, int begin)
    {
        var nesting = new BlockNesting();
        var statementEnds = new List<int>();
        var lastEnd = -1;
        for (var k = begin; k < tokens.Count; k++)
        {
            nesting.Read(tokens[k]);
            if (nesting.Depth == 0)
            {
                // The END is closed by the token after it.
                return (lastEnd, statementEnds);
            }

            if (tokens[k].Is("END"))
            {
                lastEnd = k;
            }
            else if (tokens[k].Kind == MySqlTokenKind.Semicolon && nesting.Depth == 1)
            {
                statementEnds.Add(tokens[k].Start);
            }
        }

        nesting.Finish();
        return (nesting.Depth == 0 ? lastEnd : -1, statementEnds);
    }

    // The statements of a block's body: the text between one statement's semicolon and the next.
    private static List<ISqlBreakdown> ReadStatements(BlockBreakdown block, string body, List<int> statementEnds)
    {
        var statements = new List<ISqlBreakdown>();
        var start = 0;
        foreach (var end in statementEnds.Append(body.Length))
        {
            if (block.HasCode(body[start..end]))
            {
                statements.Add(block.ParseStatement(body[start..end]));
            }

            start = end + 1;
        }

        return statements;
    }
}
