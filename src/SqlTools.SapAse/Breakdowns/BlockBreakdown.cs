using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Represents a SAP ASE <c>BEGIN ... END</c> block (#183): statements run as one, as the body of an IF, a WHILE or a
/// procedure is. Each statement in it is broken down by <see cref="StatementBreakdown"/>, so a block in it is a block
/// too, and an IF, a DECLARE or a PRINT is kept as its text. <c>BEGIN TRAN</c> isn't a block: see
/// <see cref="TransactionBreakdown"/>.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

    /// <summary>
    /// Gets or sets the statements of the block, in order. The comments before the block go with the first.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets the block, each statement indented on its own lines.
    /// </summary>
    /// <returns>The block, from BEGIN to END.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("BEGIN");
        foreach (var sql in Statements.Select(statement => statement.GetSql(includeSetupFinish: false).Trim()))
        {
            sb.AppendLine(AseText.Indent(sql, AseParsing.Margin));
        }

        return sb.AppendLine("END").ToString();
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
    /// Parses a SAP ASE block.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <returns>The block's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql) => AseParsing.Parse<BlockBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a SAP ASE block.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result) => TryParse(sql, out result, out _);

    /// <summary>
    /// Attempts to parse a SAP ASE block.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
        => AseParsing.TryParse<BlockBreakdown>(sql, "BEGIN statements END", Read, out result, out errorMessage);

    private static BlockBreakdown? Read(string statement)
    {
        var tokens = AseText.Tokenize(statement);
        if (!ScriptSplitter.IsBlockStart(tokens, 0) || ScriptSplitter.ClosingEnd(tokens, 0) != tokens.Count - 1) return null;

        // Comments before the block go with its first statement.
        var body = statement[..tokens[0].Start] + statement[tokens[0].End..tokens[^1].Start];
        return new BlockBreakdown { Statements = ScriptSplitter.SplitBatch(body).ConvertAll(StatementBreakdown.Parse) };
    }
}
