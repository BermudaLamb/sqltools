using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.BigQuery;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Represents a BigQuery block (#181): <c>[label:] BEGIN statements [EXCEPTION WHEN ERROR THEN statements] END [label]</c>.
/// Each statement of its body is broken down by <see cref="StatementBreakdown"/>; a DECLARE, a SET, an IF or a loop is
/// kept as its text. <c>BEGIN TRANSACTION</c> isn't a block: see <see cref="TransactionBreakdown"/>.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SqlTextRules.BackslashEscapes | SqlTextRules.HashComments;

    /// <summary>
    /// Gets or sets the block's label; null when it has none.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Gets or sets the statements of the block's body, in order, without the semicolons that end them.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets or sets the exception handler between EXCEPTION and END, as written: <c>WHEN ERROR THEN</c> and its
    /// statements; null when there's none.
    /// </summary>
    public string? ExceptionSection { get; set; }

    /// <summary>
    /// Gets a value indicating whether the block has an exception handler.
    /// </summary>
    public bool IsUsingExceptionSection => !string.IsNullOrWhiteSpace(ExceptionSection);

    /// <summary>
    /// Gets the block, each statement indented and ending with a semicolon.
    /// </summary>
    /// <returns>The block, ending with <c>END</c> or <c>END label</c>; a script adds its semicolon.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(Label)) sb.Append(Label).Append(": ");
        sb.AppendLine("BEGIN");
        foreach (var sql in Statements.Select(statement => statement.GetSql(includeSetupFinish: false).Trim()))
        {
            sb.AppendLine(BigQueryText.Indent(BigQueryText.Terminated(sql), BigQueryParsing.Margin));
        }

        if (IsUsingExceptionSection)
        {
            sb.AppendLine("EXCEPTION");
            sb.AppendLine(BigQueryText.Indent(ExceptionSection, BigQueryParsing.Margin));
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
    /// Parses a BigQuery block.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <returns>The block's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql) => BigQueryParsing.Parse<BlockBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BigQuery block.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a BigQuery block. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The block to parse, starting with BEGIN or a label.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
        => BigQueryParsing.TryParse<BlockBreakdown>(
            sql, "[label:] BEGIN statements END", Read, out result, out errorMessage);

    private static BlockBreakdown? Read(string statement)
    {
        var tokens = BigQueryText.Tokenize(statement);
        var begin = tokens is [{ Kind: BigQueryTokenKind.Word }, { Kind: BigQueryTokenKind.Colon }, ..] ? 2 : 0;
        if (tokens.Count < begin + 2 || !tokens[begin].Is("BEGIN") || BlockNesting.IsTransactionStart(tokens[begin + 1])) return null;

        var nesting = new BlockNesting();
        tokens.GetRange(0, begin + 1).ForEach(nesting.Read);
        var block = new BlockBreakdown { Label = begin == 0 ? null : statement[tokens[0].Start..tokens[0].End] };

        // Comments before the block go with its first statement.
        var start = tokens[begin].End;
        var lead = statement[..tokens[0].Start];
        var exception = -1;
        for (var k = begin + 1; k < tokens.Count; k++)
        {
            var isDirect = nesting.Depth == 1;
            var isAtStart = nesting.IsAtStart;
            nesting.Read(tokens[k]);
            if (nesting.Depth == 0)
            {
                // Only the label can come after the END.
                if (k + 2 < tokens.Count || (k + 1 < tokens.Count && begin == 0)) return null;

                if (exception < 0) block.AddStatement(lead + statement[start..tokens[k].Start]);
                else block.ExceptionSection = statement[exception..tokens[k].Start].Trim();
                return block;
            }

            if (!isDirect || exception >= 0) continue;
            if (tokens[k].Kind == BigQueryTokenKind.Semicolon)
            {
                block.AddStatement(lead + statement[start..tokens[k].Start]);
                start = tokens[k].End;
                lead = string.Empty;
            }
            else if (isAtStart && tokens[k].Is("EXCEPTION"))
            {
                block.AddStatement(lead + statement[start..tokens[k].Start]);
                exception = tokens[k].End;
            }
        }

        return null;
    }

    // Comments after the last statement are kept too, as text.
    private void AddStatement(string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) Statements.Add(StatementBreakdown.Parse(text));
    }
}
