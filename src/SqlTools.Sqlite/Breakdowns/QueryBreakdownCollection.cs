using System.Diagnostics.CodeAnalysis;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// The statements of a SQLite script (#180), each broken down by <see cref="StatementBreakdown"/>.
/// <see cref="StatementCollectionBase{TQuery}.QueryBreakdowns"/> are its queries, which the analysis methods cover.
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
    /// Initializes a new instance of the <see cref="QueryBreakdownCollection"/> class with initial breakdowns.
    /// </summary>
    /// <param name="breakdowns">The breakdowns, or null for none.</param>
    public QueryBreakdownCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
    {
    }

    /// <summary>
    /// Gets ";", which ends a statement in SQLite: it has no GO (#239).
    /// </summary>
    protected override string DefaultSeparator => ";";

    /// <summary>
    /// Splits a script into its statements, trimmed and without the semicolons that end them. A semicolon in a
    /// string, a comment or a trigger's body ends none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The statements, in order.</returns>
    public static IReadOnlyList<string> SplitStatements(string script) => ScriptSplitter.Split(script);

    /// <summary>
    /// Gets the collection as a SQLite script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    public override string GetScript()
        => string.Join(
            Environment.NewLine,
            Breakdowns.Select(breakdown => breakdown.GetSql().Trim()).Where(SqliteText.HasCode).Select(SqliteParsing.Terminated));

    /// <summary>
    /// Gets the collection as a SQLite script, each statement ending with a semicolon.
    /// </summary>
    /// <returns>The script.</returns>
    [Obsolete("Use GetScript() (#327).")]
    [SuppressMessage("Info Code Smell", "S1133:Deprecated code should be removed", Justification = "Kept so code written against it still compiles; GetScript() replaces it (#327).")]
    public string GetSqliteScript() => GetScript();

    /// <summary>
    /// Splits a script into its statements and breaks each down by <see cref="StatementBreakdown"/>.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The breakdowns, in order.</returns>
    protected override IEnumerable<ISqlBreakdown> ReadScript(string script)
        => SplitStatements(script).Select(StatementBreakdown.Parse);
}
