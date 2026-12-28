using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Lexing;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.SqlAnywhere;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>What a statement that controls a SQL Anywhere transaction does (#184).</summary>
public enum TransactionAction
{
    /// <summary>BEGIN TRAN or BEGIN TRANSACTION: starts a transaction.</summary>
    Begin,

    /// <summary>COMMIT: ends the transaction and keeps its changes.</summary>
    Commit,

    /// <summary>ROLLBACK: undoes the transaction's changes, or those since a savepoint.</summary>
    Rollback,

    /// <summary>SAVEPOINT, or Transact-SQL's SAVE TRAN: marks a savepoint to roll back to.</summary>
    Save,

    /// <summary>RELEASE SAVEPOINT: lets a savepoint go.</summary>
    Release,
}

/// <summary>
/// Represents a statement that controls a SQL Anywhere transaction (#184): <c>BEGIN TRAN[SACTION] [name]</c>,
/// <c>COMMIT [TRAN | TRANSACTION | WORK] [name]</c>, <c>ROLLBACK [TRAN | TRANSACTION | WORK] [name]</c>,
/// <c>ROLLBACK TO SAVEPOINT [name]</c>, <c>SAVEPOINT [name]</c>, <c>RELEASE SAVEPOINT [name]</c> and Transact-SQL's
/// <c>SAVE TRAN[SACTION] name</c>. A BEGIN without TRAN starts a block: see <see cref="BlockBreakdown"/>.
/// </summary>
public class TransactionBreakdown : SqlBreakdownBase
{
    /// <inheritdoc/>
    protected override SqlTextRules TextRules => SaText.Rules;

    /// <summary>
    /// Gets or sets the statement as written, such as <c>SAVEPOINT before_load</c>, with its comments.
    /// </summary>
    public SqlClause Statement { get; set; } = new();

    /// <summary>
    /// Gets what the statement does; null when it isn't one that controls a transaction.
    /// </summary>
    public TransactionAction? Action => ActionOf(SaText.Tokenize(Statement.Clause ?? string.Empty));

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
        clone.Statement = SaParsing.Copy(Statement);
        return clone;
    }

    /// <summary>
    /// Parses a statement that controls a transaction.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The statement's breakdown.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static TransactionBreakdown Parse(string sql, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
        => SaParsing.Parse<TransactionBreakdown>(sql, syntax, TryParse);

    /// <summary>
    /// Attempts to parse a statement that controls a transaction, written in Watcom SQL.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, out TransactionBreakdown result, out string errorMessage)
        => TryParse(sql, SqlAnywhereSyntax.Watcom, out result, out errorMessage);

    /// <summary>
    /// Attempts to parse a statement that controls a transaction.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="syntax">The dialect it's written in.</param>
    /// <param name="result">The statement's breakdown, or null when it isn't parsed.</param>
    /// <param name="errorMessage">Why it isn't parsed, or empty.</param>
    /// <returns>True if parsing succeeded; false otherwise.</returns>
    public static bool TryParse(string sql, SqlAnywhereSyntax syntax, out TransactionBreakdown result, out string errorMessage)
        => SaParsing.TryParse<TransactionBreakdown>(
            sql, syntax, "BEGIN TRAN, COMMIT, ROLLBACK, SAVEPOINT, RELEASE SAVEPOINT or SAVE TRAN", Read, out result, out errorMessage);

    private static TransactionBreakdown? Read(string statement)
    {
        if (ActionOf(SaText.Tokenize(statement)) is null) return null;

        var transaction = new TransactionBreakdown();
        SaParsing.Fill(transaction.Statement, statement);
        return transaction;
    }

    private static TransactionAction? ActionOf(List<RegexToken> tokens)
    {
        if (tokens.Count == 0) return null;

        var rest = tokens.Skip(1).ToList();
        var isTran = rest.Count > 0 && rest[0].IsAny("TRAN", "TRANSACTION");
        var isWork = rest.Count > 0 && rest[0].IsAny("TRAN", "TRANSACTION", "WORK");
        var named = isWork ? rest.Skip(1).ToList() : rest;
        var isPlain = IsOptionalName(named);
        return tokens[0].Text switch
        {
            "BEGIN" when isTran && isPlain => TransactionAction.Begin,
            "SAVE" when isTran && named.Count == 1 && IsName(named[0]) => TransactionAction.Save,
            "SAVEPOINT" when IsOptionalName(rest) => TransactionAction.Save,
            "RELEASE" when rest.Count > 0 && rest[0].Is("SAVEPOINT") && IsOptionalName(rest.Skip(1).ToList()) => TransactionAction.Release,
            "ROLLBACK" when rest.Count > 1 && rest[0].Is("TO") && rest[1].Is("SAVEPOINT") && IsOptionalName(rest.Skip(2).ToList()) => TransactionAction.Rollback,
            "COMMIT" or "ROLLBACK" when isPlain && !(named.Count == 1 && named[0].Is("TRIGGER")) => Plain(tokens[0]),
            _ => null,
        };
    }

    private static bool IsOptionalName(List<RegexToken> tokens) => tokens.Count == 0 || (tokens.Count == 1 && IsName(tokens[0]));

    private static TransactionAction Plain(RegexToken first) => first.Is("COMMIT") ? TransactionAction.Commit : TransactionAction.Rollback;

    // A transaction's or savepoint's name, or a variable that holds it.
    private static bool IsName(RegexToken token) => token.Kind is RegexTokenKind.Word or RegexTokenKind.Variable or RegexTokenKind.QuotedName;
}
