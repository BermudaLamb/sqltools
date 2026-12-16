using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Represents a statement that controls a SQLite transaction (#180): BEGIN, COMMIT, END or ROLLBACK, kept as its
/// text. <c>BEGIN ... END</c> looks like a block but isn't one, so it's written with a comment that says so.
/// </summary>
public class TransactionBreakdown : SqlBreakdownBase
{
    private static readonly StatementParser Parser = new();

    private static readonly Dictionary<string, string> Notes = new(StringComparer.Ordinal)
    {
        ["BEGIN"] = "-- SQLite: BEGIN starts a transaction; it is not a block.",
        ["COMMIT"] = "-- SQLite: COMMIT ends the transaction and keeps its changes.",
        ["END"] = "-- SQLite: END commits the transaction, as COMMIT does; it does not close a block.",
        ["ROLLBACK"] = "-- SQLite: ROLLBACK undoes the transaction's changes.",
    };

    /// <summary>
    /// Gets or sets the statement as written, such as <c>BEGIN IMMEDIATE TRANSACTION</c>, with the comments that
    /// came with it as its comment.
    /// </summary>
    public SqlClause Statement { get; set; } = new();

    /// <summary>
    /// Gets the comment that says what the statement does in SQLite; null when it isn't BEGIN, COMMIT, END or ROLLBACK.
    /// </summary>
    public string? Note => Notes.GetValueOrDefault(SqliteText.FirstWord(Statement.Clause ?? string.Empty) ?? string.Empty);

    /// <summary>
    /// Gets the statement, below its note and its own comments.
    /// </summary>
    /// <returns>The SQL statement.</returns>
    protected override string GetSqlBreakdown()
        => string.Join(
            Environment.NewLine,
            new[] { Note, Statement.Comment, Statement.Clause }.Where(line => !string.IsNullOrWhiteSpace(line)));

    /// <summary>
    /// Creates a deep clone of this statement.
    /// </summary>
    /// <returns>A cloned instance.</returns>
    public override object Clone()
    {
        var clone = (TransactionBreakdown)base.Clone();
        clone.Statement = new SqlClause { Clause = Statement.Clause, Comment = Statement.Comment };
        return clone;
    }

    /// <summary>
    /// Parses a BEGIN, COMMIT, END or ROLLBACK statement.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <returns>The parsed statement.</returns>
    /// <exception cref="ArgumentNullException">Thrown when sql is null or empty.</exception>
    /// <exception cref="FormatException">Thrown when the SQL statement cannot be parsed.</exception>
    public static TransactionBreakdown Parse(string sql) => SqliteParsing.Parse<TransactionBreakdown>(sql, TryParse);

    /// <summary>
    /// Attempts to parse a BEGIN, COMMIT, END or ROLLBACK statement. A closing semicolon is left out.
    /// </summary>
    /// <param name="sql">The statement to parse.</param>
    /// <param name="result">The parsed statement if successful, or null if parsing failed.</param>
    /// <param name="errorMessage">Why parsing failed, or empty.</param>
    /// <returns>true if the SQL was successfully parsed; otherwise, false.</returns>
    public static bool TryParse(string sql, out TransactionBreakdown result, out string errorMessage)
        => SqliteParsing.TryParse<TransactionBreakdown>(sql, "BEGIN, COMMIT, END or ROLLBACK", Read, out result, out errorMessage);

    private static TransactionBreakdown? Read(string statement)
    {
        var text = Parser.ExtractSqlComments(statement, out var comments).Trim();
        var transaction = new TransactionBreakdown { Statement = new SqlClause { Clause = text } };
        if (transaction.Note is not { } note) return null;

        // The note is written anyway, so one written before isn't kept too.
        comments.Remove(note);
        if (comments.Count > 0) transaction.Statement.Comment = SqlUtils.JoinComments(comments);
        return transaction;
    }
}
