using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>What a statement that controls a Redshift transaction does (#182).</summary>
public enum TransactionAction
{
    /// <summary>BEGIN or START TRANSACTION: starts a transaction.</summary>
    Begin,

    /// <summary>COMMIT or END: ends the transaction and keeps its changes.</summary>
    Commit,

    /// <summary>ROLLBACK or ABORT: ends the transaction and undoes its changes.</summary>
    Rollback,
}

/// <summary>
/// Represents a statement that controls a Redshift transaction (#182): <c>BEGIN</c> or <c>START TRANSACTION</c>,
/// <c>COMMIT</c> or <c>END</c>, and <c>ROLLBACK</c> or <c>ABORT</c>, each with or without TRANSACTION or WORK, and a
/// BEGIN with its isolation level. A BEGIN like that isn't a PL/pgSQL block's.
/// </summary>
public class TransactionBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => RedshiftText.Rules;

    /// <summary>
    /// Gets or sets the statement as written, such as <c>BEGIN TRANSACTION</c>, with its comments.
    /// </summary>
    public SqlClause Statement { get; set; } = new();

    /// <summary>
    /// Gets what the statement does; null when it isn't one that controls a transaction.
    /// </summary>
    public TransactionAction? Action => ActionOf(RedshiftText.Tokenize(Statement.Clause ?? string.Empty));

    /// <summary>
    /// Gets the statement, below its comments.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected override string GetSqlBreakdown()
    {
        string?[] lines = [Statement.Comment, Statement.Clause];
        return string.Join(Environment.NewLine, lines.Where(line => !string.IsNullOrEmpty(line)));
    }

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (TransactionBreakdown)base.Clone();
        clone.Statement = RedshiftParsing.Copy(Statement);
        return clone;
    }

    /// <summary>
    /// Parses a statement that controls a transaction.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static TransactionBreakdown Parse(string sql) => RedshiftParsing.Parse<TransactionBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a statement that controls a transaction. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out TransactionBreakdown result, out string errorMessage)
        => RedshiftParsing.TryParse<TransactionBreakdown>(
            sql, "BEGIN, START TRANSACTION, COMMIT, END, ROLLBACK or ABORT", Read, out result, out errorMessage);

    private static TransactionBreakdown? Read(string statement)
    {
        if (ActionOf(RedshiftText.Tokenize(statement)) is null) return null;

        var transaction = new TransactionBreakdown();
        RedshiftParsing.Fill(transaction.Statement, statement);
        return transaction;
    }

    private static TransactionAction? ActionOf(List<RedshiftToken> tokens)
    {
        if (tokens.Count == 0) return null;

        var rest = tokens.Skip(1).ToList();
        var isPlain = rest.Count == 0 || (rest.Count == 1 && rest[0].IsAny("TRANSACTION", "WORK"));
        return tokens[0].Text switch
        {
            // BEGIN [TRANSACTION | WORK] [ISOLATION LEVEL ...] [READ WRITE | READ ONLY]
            "BEGIN" when rest.Count == 0 || rest[0].IsAny("TRANSACTION", "WORK", "ISOLATION", "READ") => TransactionAction.Begin,
            "START" when rest.Count > 0 && rest[0].Is("TRANSACTION") => TransactionAction.Begin,
            "COMMIT" or "END" when isPlain => TransactionAction.Commit,
            "ROLLBACK" or "ABORT" when isPlain => TransactionAction.Rollback,
            _ => null,
        };
    }
}
