using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Oracle;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Represents an Oracle anonymous PL/SQL block (#170): <c>[DECLARE declarations] BEGIN statements
/// [EXCEPTION handlers] END;</c>. Each statement of its body is broken down by <see cref="StatementBreakdown"/>,
/// so a SELECT, INSERT, UPDATE, DELETE, call or nested block is one, and anything else (an assignment,
/// an IF, a loop) is kept as its text. The declarations and exception handlers are kept as text.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    private const string Indent = "     ";

    /// <summary>
    /// Initializes a new instance of the <see cref="BlockBreakdown"/> class.
    /// </summary>
    public BlockBreakdown()
    {
        Statements = [];
    }

    /// <summary>
    /// Gets or sets the declarations between DECLARE and BEGIN, each ending with its semicolon; null when there's no DECLARE.
    /// </summary>
    public string? DeclareSection { get; set; }

    /// <summary>
    /// Gets or sets the statements of the block's body, in order, without the semicolons that end them.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; }

    /// <summary>
    /// Gets or sets the exception handlers between EXCEPTION and END; null when there are none.
    /// </summary>
    public string? ExceptionSection { get; set; }

    /// <summary>
    /// Gets a value indicating whether the block has declarations.
    /// </summary>
    public bool IsUsingDeclareSection => !string.IsNullOrWhiteSpace(DeclareSection);

    /// <summary>
    /// Gets a value indicating whether the block has exception handlers.
    /// </summary>
    public bool IsUsingExceptionSection => !string.IsNullOrWhiteSpace(ExceptionSection);

    /// <summary>
    /// Gets the block as a string, each section's text indented under its keyword and each statement ending with a semicolon.
    /// </summary>
    /// <returns>The block, ending with <c>END;</c>.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (IsUsingDeclareSection)
        {
            sb.AppendLine("DECLARE");
            sb.AppendLine(SqlUtils.IndentBlock(DeclareSection, Indent));
        }

        sb.AppendLine("BEGIN");
        foreach (var statement in Statements)
        {
            sb.AppendLine(SqlUtils.IndentBlock(Terminated(statement), Indent));
        }

        if (IsUsingExceptionSection)
        {
            sb.AppendLine("EXCEPTION");
            sb.AppendLine(SqlUtils.IndentBlock(ExceptionSection, Indent));
        }

        sb.AppendLine("END;");
        return sb.ToString();
    }

    /// <summary>
    /// Creates a deep clone of this block, its statements cloned too.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (BlockBreakdown)base.Clone();
        clone.Statements = Statements.Select(statement => (ISqlBreakdown)statement.Clone()).ToList();
        return clone;
    }

    #region Parse Methods

    /// <summary>
    /// Parses an Oracle anonymous block into a BlockBreakdown object.
    /// </summary>
    /// <param name="sql">The block to parse, starting with DECLARE or BEGIN.</param>
    /// <returns>A BlockBreakdown object representing the parsed block.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentNullException(nameof(sql), "SQL statement cannot be null or empty.");
        }

        if (!TryParse(sql, out var result, out var error))
        {
            throw new FormatException($"Failed to parse block: {error}");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse an Oracle anonymous block into a BlockBreakdown object. What follows the block's END,
    /// such as its semicolon or a <c>/</c> line, is left out.
    /// </summary>
    /// <param name="sql">The block to parse, starting with DECLARE or BEGIN.</param>
    /// <param name="result">When this method returns, contains the parsed BlockBreakdown if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">When this method returns false, contains a message describing why parsing failed.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
    {
        result = null!;
        errorMessage = null!;
        if (string.IsNullOrWhiteSpace(sql))
        {
            errorMessage = "SQL statement cannot be null or empty.";
            return false;
        }

        var tokens = PlSqlText.Tokenize(sql);
        var first = tokens.Find(token => token.Kind == PlSqlTokenKind.Word);
        if (!first.Is("DECLARE") && !first.Is("BEGIN"))
        {
            errorMessage = "A block must start with DECLARE or BEGIN.";
            return false;
        }

        var layout = BlockLayout.Read(tokens);
        if (layout.Begin is not { } begin || layout.End < 0)
        {
            errorMessage = "Could not find the block's BEGIN and the END that closes it.";
            return false;
        }

        var bodyEnd = layout.ExceptionStart < 0 ? layout.End : layout.ExceptionStart;
        result = new BlockBreakdown
        {
            DeclareSection = first.Is("DECLARE") ? NullIfBlank(sql[first.End..begin.Start]) : null,
            Statements = ReadStatements(sql, begin.End, bodyEnd, layout.StatementEnds),
            ExceptionSection = layout.ExceptionStart < 0
                ? null
                : NullIfBlank(sql[(layout.ExceptionStart + "EXCEPTION".Length)..layout.End]),
            RawSql = sql.Trim()
        };

        return true;
    }

    #endregion

    // The statement with the semicolon that ends it in a block; a comment on its own gets none.
    private static string Terminated(ISqlBreakdown statement)
    {
        var text = statement.GetSql(includeSetupFinish: false).Trim();
        return !PlSqlText.HasCode(text) || text.EndsWith(';') ? text : $"{text};";
    }

    // The body's statements: the text between one statement's semicolon and the next.
    private static List<ISqlBreakdown> ReadStatements(string sql, int bodyStart, int bodyEnd, List<int> statementEnds)
    {
        var statements = new List<ISqlBreakdown>();
        var start = bodyStart;
        foreach (var end in statementEnds.Append(bodyEnd))
        {
            var text = sql[start..end].Trim();
            if (text.Length > 0)
            {
                statements.Add(StatementBreakdown.Parse(text));
            }

            start = end + 1;
        }

        return statements;
    }

    private static string? NullIfBlank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>
    /// Where a block's BEGIN, EXCEPTION and END are, and the semicolons that end its body's own statements:
    /// those directly in the block, not in a nested block, IF, LOOP or CASE.
    /// </summary>
    private sealed class BlockLayout
    {
        private readonly BlockNesting _nesting = new();

        internal PlSqlToken? Begin { get; private set; }

        internal int ExceptionStart { get; private set; } = -1;

        internal int End { get; private set; } = -1;

        internal List<int> StatementEnds { get; } = [];

        internal static BlockLayout Read(List<PlSqlToken> tokens)
        {
            var layout = new BlockLayout();
            foreach (var token in tokens.TakeWhile(_ => layout.End < 0))
            {
                layout.Read(token);
            }

            return layout;
        }

        private void Read(PlSqlToken token)
        {
            var depth = _nesting.Depth;
            _nesting.Read(token);
            if (Begin is null)
            {
                // The block's own BEGIN: the first, or DECLARE's.
                if (token.Is("BEGIN") && _nesting.Depth == 1) Begin = token;
                return;
            }

            if (token.Is("END") && _nesting.Depth == 0)
            {
                End = token.Start;
            }
            else if (depth == 1 && ExceptionStart < 0)
            {
                ReadBodyToken(token);
            }
        }

        private void ReadBodyToken(PlSqlToken token)
        {
            if (token.Is("EXCEPTION"))
            {
                ExceptionStart = token.Start;
            }
            else if (token.Kind == PlSqlTokenKind.Semicolon)
            {
                StatementEnds.Add(token.Start);
            }
        }
    }
}
