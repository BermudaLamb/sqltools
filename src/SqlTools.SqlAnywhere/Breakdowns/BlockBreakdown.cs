using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Represents a SQL Anywhere <c>BEGIN ... END</c> block (#184), a compound statement: statements run as one, as the
/// body of a procedure, an IF or a loop is. In Watcom SQL each statement in it ends with a semicolon, and a block can
/// be <c>BEGIN ATOMIC</c>; in Transact-SQL nothing is needed between them. Each statement in it is broken down by
/// <see cref="StatementBreakdown"/>, so a block in it is a block too, and a DECLARE, an IF or a loop is kept as its
/// text. <c>BEGIN TRAN</c> isn't a block: see <see cref="TransactionBreakdown"/>.
/// </summary>
public class BlockBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

    /// <summary>
    /// Gets or sets the dialect the block is written in, which decides whether its statements end with a semicolon:
    /// they do in Watcom SQL, the default.
    /// </summary>
    public SqlAnywhereSyntax Syntax { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the block is <c>BEGIN ATOMIC</c>: its statements all run, or none
    /// do. Watcom SQL only.
    /// </summary>
    public bool IsAtomic { get; set; }

    /// <summary>
    /// Gets or sets the statements of the block, in order. The comments before the block go with the first.
    /// </summary>
    public List<ISqlBreakdown> Statements { get; set; } = [];

    /// <summary>
    /// Gets the block, each statement indented on its own lines, and in Watcom SQL ending with a semicolon.
    /// </summary>
    /// <returns>The block, from BEGIN to END.</returns>
    protected override string GetSqlBreakdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine(IsAtomic ? "BEGIN ATOMIC" : "BEGIN");
        var isWatcom = Syntax == SqlAnywhereSyntax.Watcom;
        foreach (var sql in Statements.Select(statement => statement.GetSql(includeSetupFinish: false).Trim()))
        {
            sb.AppendLine(SaText.Indent(isWatcom ? SqlUtils.TerminateStatement(sql, SaText.Rules) : sql, SaParsing.Margin));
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
    /// Parses a SQL Anywhere block.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The block's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the block cannot be parsed.</exception>
    public static BlockBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<BlockBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a SQL Anywhere block written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result) => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out _);

    /// <summary>
    /// Attempts to parse a SQL Anywhere block written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out BlockBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a SQL Anywhere block.
    /// </summary>
    /// <param name="sql">The block to parse, from BEGIN to END.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The block's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out BlockBreakdown result, out string errorMessage)
        => SaParsing.TryParse<BlockBreakdown>(sql, syntax, "BEGIN statements END", statement => Read(statement, syntax), out result, out errorMessage);

    private static BlockBreakdown? Read(string statement, SqlAnywhereSyntax syntax)
    {
        var tokens = SaText.Tokenize(statement);
        if (!ScriptSplitter.IsBlockStart(tokens, 0) || ScriptSplitter.ClosingEnd(tokens, 0, syntax) != tokens.Count - 1) return null;

        var isAtomic = syntax == SqlAnywhereSyntax.Watcom && SaText.At(tokens, 1).Is("ATOMIC");
        var isNotAtomic = syntax == SqlAnywhereSyntax.Watcom && SaText.At(tokens, 1).Is("NOT") && SaText.At(tokens, 2).Is("ATOMIC");
        var first = 0;
        if (isAtomic) first = 1;
        if (isNotAtomic) first = 2;

        // Comments before the block go with its first statement.
        var body = statement[..tokens[0].Start] + statement[tokens[first].End..tokens[^1].Start];
        return new BlockBreakdown
        {
            Syntax = syntax,
            IsAtomic = isAtomic,
            Statements = ScriptSplitter.SplitBatch(body, syntax).ConvertAll(sql => StatementBreakdown.Parse(sql, syntax)),
        };
    }
}
