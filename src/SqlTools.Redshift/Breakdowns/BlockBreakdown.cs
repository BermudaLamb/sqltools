using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Represents a Redshift PL/pgSQL block (#182), the body of a stored procedure:
/// <c>[&lt;&lt;label&gt;&gt;] [DECLARE declarations] BEGIN statements [EXCEPTION WHEN ... THEN statements] END [label]</c>.
/// Each statement of its body is broken down by <see cref="StatementBreakdown"/>; an assignment, a RAISE, an IF or a
/// loop is kept as its text. <c>BEGIN;</c> and <c>BEGIN TRANSACTION</c> aren't blocks: see <see cref="TransactionBreakdown"/>.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <summary>
    /// Gets or sets the block's label, without its angle brackets; null when it has none.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Gets or sets the declarations between DECLARE and BEGIN, as written, each ending with its semicolon; null when
    /// there are none.
    /// </summary>
    public string? Declarations { get; set; }

    /// <summary>
    /// Gets a value indicating whether the block declares variables.
    /// </summary>
    public bool IsUsingDeclarations => !string.IsNullOrWhiteSpace(Declarations);

    /// <summary>
    /// Gets or sets the statements of the block's body, in order, without the semicolons that end them.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets or sets the exception handlers between EXCEPTION and END, as written, such as
    /// <c>WHEN OTHERS THEN RAISE INFO 'failed';</c>; null when there are none.
    /// </summary>
    public string? ExceptionSection { get; set; }

    /// <summary>
    /// Gets a value indicating whether the block has exception handlers.
    /// </summary>
    public bool IsUsingExceptionSection => !string.IsNullOrWhiteSpace(ExceptionSection);

    /// <summary>
    /// Gets the block, each statement indented and ending with a semicolon.
    /// </summary>
    /// <returns>The block, ending with <c>END</c> or <c>END label</c>; a procedure's body adds its semicolon.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(Label)) sb.AppendLine($"<<{Label}>>");
        if (IsUsingDeclarations)
        {
            sb.AppendLine("DECLARE");
            sb.AppendLine(RedshiftText.Indent(Declarations!.Trim(), RedshiftParsing.Margin));
        }

        sb.AppendLine("BEGIN");
        foreach (var sql in Statements.Select(statement => statement.GetSql(includeSetupFinish: false).Trim()))
        {
            sb.AppendLine(RedshiftText.Indent(RedshiftText.Terminated(sql), RedshiftParsing.Margin));
        }

        if (IsUsingExceptionSection)
        {
            sb.AppendLine("EXCEPTION");
            sb.AppendLine(RedshiftText.Indent(ExceptionSection, RedshiftParsing.Margin));
        }

        return sb.AppendLine($"END {Label}".TrimEnd()).ToString();
    }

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

    /// <summary>
    /// Parses a Redshift PL/pgSQL block.
    /// </summary>
    /// <param name="sql">The block to parse, starting with its label, DECLARE or BEGIN.</param>
    /// <returns>The block's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql) => RedshiftParsing.Parse<BlockBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a Redshift PL/pgSQL block.
    /// </summary>
    /// <param name="sql">The block to parse, starting with its label, DECLARE or BEGIN.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a Redshift PL/pgSQL block. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The block to parse, starting with its label, DECLARE or BEGIN.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<BlockBreakdown>(
            sql, "[<<label>>] [DECLARE declarations] BEGIN statements END [label]", Read, out result, out errorMessage);

    private static BlockBreakdown? Read(string statement)
    {
        var tokens = RedshiftText.Tokenize(statement);
        var block = new BlockBreakdown();
        var at = 0;
        if (tokens[0].Kind == RedshiftTokenKind.Label)
        {
            block.Label = statement[tokens[0].Start..tokens[0].End].Trim('<', '>', ' ', '\t', '\r', '\n');
            at = 1;
        }

        var begin = at;
        if (at < tokens.Count && tokens[at].Is("DECLARE"))
        {
            begin = tokens.FindIndex(at + 1, token => token.Depth == 0 && token.Is("BEGIN"));
            if (begin < 0) return null;
            block.Declarations = statement[tokens[at].End..tokens[begin].Start].Trim();
        }

        if (begin + 1 >= tokens.Count || !tokens[begin].Is("BEGIN") || BlockNesting.IsTransactionStart(tokens[begin + 1])) return null;

        return block.ReadBody(statement, tokens, begin) ? block : null;
    }

    // The statements from the BEGIN at begin to the END that closes it, after which only the label can come.
    private bool ReadBody(string statement, List<RedshiftToken> tokens, int begin)
    {
        var nesting = new BlockNesting();
        nesting.Read(tokens, begin);

        // Comments before the block go with its first statement.
        var start = tokens[begin].End;
        var lead = statement[..tokens[0].Start];
        var exception = -1;
        for (var k = begin + 1; k < tokens.Count; k++)
        {
            var isDirect = nesting.Depth == 1;
            var isAtStart = nesting.IsAtStart;
            nesting.Read(tokens, k);
            if (nesting.Depth == 0)
            {
                if (!IsEnd(tokens, k)) return false;

                if (exception < 0) AddStatement(lead + statement[start..tokens[k].Start]);
                else ExceptionSection = statement[exception..tokens[k].Start].Trim();
                return true;
            }

            if (!isDirect || exception >= 0) continue;
            if (tokens[k].Kind == RedshiftTokenKind.Semicolon)
            {
                AddStatement(lead + statement[start..tokens[k].Start]);
                start = tokens[k].End;
                lead = string.Empty;
            }
            else if (isAtStart && tokens[k].Is("EXCEPTION"))
            {
                AddStatement(lead + statement[start..tokens[k].Start]);
                exception = tokens[k].End;
            }
        }

        return false;
    }

    // The END at k ends the text, or has the block's label after it.
    private bool IsEnd(List<RedshiftToken> tokens, int k)
        => k + 1 == tokens.Count
            || (k + 2 == tokens.Count && string.Equals(tokens[k + 1].Text, Label, StringComparison.OrdinalIgnoreCase));

    // Comments after the last statement are kept too, as text.
    private void AddStatement(string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) Statements.Add(StatementBreakdown.Parse(text));
    }
}
