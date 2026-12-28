using System.Diagnostics.CodeAnalysis;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.BigQuery;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// The statements of a BigQuery script (#181), each broken down by <see cref="StatementBreakdown"/>. The analysis
/// methods cover its queries, which are in <see cref="StatementCollectionBase{TQuery}.QueryBreakdowns"/>; those inside
/// blocks aren't among them.
/// </summary>
public class QueryBreakdownCollection : StatementCollectionBase<QueryBreakdown>
{
    /// <summary>
    /// Initializes a new, empty instance of the <see cref="QueryBreakdownCollection"/> class.
    /// </summary>
    public QueryBreakdownCollection() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with breakdowns.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, in order.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
    {
    }

    /// <summary>
    /// Gets ";", which ends a statement in BigQuery: it has no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Gets GoogleSQL's rules for strings and comments.
    /// </summary>
    protected override SqlTextRules TextRules => BigQueryText.Rules;

    /// <summary>
    /// Splits a script into its statements, trimmed and without the semicolons that end them. A semicolon in a string,
    /// a comment, a block, an IF, a loop or a procedure's body ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script);

    /// <summary>
    /// Gets the collection as a BigQuery script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    public override string GetScript()
        => string.Join(Environment.NewLine, Breakdowns.Select(breakdown => BigQueryText.Terminated(breakdown.GetSql().Trim())));

    /// <summary>
    /// Gets the collection as a BigQuery script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    [Obsolete("Use GetScript() (#327).")]
    [SuppressMessage("Info Code Smell", "S1133:Deprecated code should be removed", Justification = "Kept so code written against it still compiles; GetScript() replaces it (#327).")]
    public string GetBigQueryScript() => GetScript();

    /// <summary>
    /// Splits a script into its statements and breaks each down by <see cref="StatementBreakdown"/>.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The breakdowns, in order.</returns>
    protected override IEnumerable<ISqlBreakdown> ReadScript(string script)
        => ScriptSplitter.Split(script).ConvertAll(StatementBreakdown.Parse);
}
