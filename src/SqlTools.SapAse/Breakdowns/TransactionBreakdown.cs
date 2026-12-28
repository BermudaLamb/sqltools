using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SapAse;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>What a statement that controls a SAP ASE transaction does (#183).</summary>
public enum TransactionAction
{
    /// <summary>BEGIN TRAN or BEGIN TRANSACTION: starts a transaction.</summary>
    Begin,

    /// <summary>COMMIT: ends the transaction and keeps its changes.</summary>
    Commit,

    /// <summary>ROLLBACK: undoes the transaction's changes, or those since a savepoint.</summary>
    Rollback,

    /// <summary>SAVE TRAN or SAVE TRANSACTION: marks a savepoint to roll back to.</summary>
    Save,
}

/// <summary>
/// Represents a statement that controls a SAP ASE transaction (#183): <c>BEGIN TRAN[SACTION] [name]</c>,
/// <c>COMMIT [TRAN | TRANSACTION | WORK] [name]</c>, <c>ROLLBACK [TRAN | TRANSACTION | WORK] [name]</c> and
/// <c>SAVE TRAN[SACTION] name</c>. A BEGIN without TRAN starts a block: see <see cref="BlockBreakdown"/>.
/// </summary>
public class TransactionBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => AseText.Rules;

    /// <summary>
    /// Gets or sets the statement as written, such as <c>BEGIN TRAN load_orders</c>, with its comments.
    /// </summary>
    public SqlClause Statement { get; set; } = new();

    /// <summary>
    /// Gets what the statement does; null when it isn't one that controls a transaction.
    /// </summary>
    public TransactionAction? Action => ActionOf(AseText.Tokenize(Statement.Clause ?? string.Empty));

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
        clone.Statement = AseParsing.Copy(Statement);
        return clone;
    }

    /// <summary>
    /// Parses a statement that controls a transaction.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static TransactionBreakdown Parse(string sql) => AseParsing.Parse<TransactionBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a statement that controls a transaction.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out TransactionBreakdown result, out string errorMessage)
        => AseParsing.TryParse<TransactionBreakdown>(
            sql, "BEGIN TRAN, COMMIT, ROLLBACK or SAVE TRAN", Read, out result, out errorMessage);

    private static TransactionBreakdown? Read(string statement)
    {
        if (ActionOf(AseText.Tokenize(statement)) is null) return null;

        var transaction = new TransactionBreakdown();
        AseParsing.Fill(transaction.Statement, statement);
        return transaction;
    }

    private static TransactionAction? ActionOf(List<RegexToken> tokens)
    {
        if (tokens.Count == 0) return null;

        var rest = tokens.Skip(1).ToList();
        var isTran = rest.Count > 0 && rest[0].IsAny("TRAN", "TRANSACTION");
        var named = isTran ? rest.Skip(1).ToList() : rest;
        var isPlain = named.Count == 0 || (named.Count == 1 && IsName(named[0]));
        return tokens[0].Text switch
        {
            "BEGIN" when isTran && isPlain => TransactionAction.Begin,
            "SAVE" when isTran && named.Count == 1 && IsName(named[0]) => TransactionAction.Save,
            "COMMIT" or "ROLLBACK" when isPlain && !(named.Count == 1 && named[0].Is("TRIGGER")) => Plain(tokens[0]),
            _ => null,
        };
    }

    private static TransactionAction Plain(RegexToken first) => first.Is("COMMIT") ? TransactionAction.Commit : TransactionAction.Rollback;

    // A transaction's or savepoint's name, or a variable that holds it.
    private static bool IsName(RegexToken token) => token.Kind is RegexTokenKind.Word or RegexTokenKind.Variable or RegexTokenKind.QuotedName;
}
