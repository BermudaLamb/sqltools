using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.Sqlite;

/// <summary>
/// Breaks down one SQLite statement by its first word (#180): a query, an INSERT or REPLACE, an UPDATE, a DELETE, a
/// trigger, or a transaction's BEGIN, COMMIT, END or ROLLBACK. Anything else, or a statement that can't be read, is
/// kept as its text in a <see cref="RawSqlBreakdown"/>.
/// </summary>
public static class StatementBreakdown
{
    /// <summary>
    /// Breaks down <paramref name="statement"/>. Its <see cref="ISqlBreakdown.RawSql"/> is the statement as given, trimmed.
    /// </summary>
    /// <param name="statement">One statement.</param>
    /// <returns>The breakdown.</returns>
    public static ISqlBreakdown Parse(string statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var text = statement.Trim();
        return SqliteText.FirstWord(text) switch
        {
            "SELECT" or "WITH" => ReadOrKeep<QueryBreakdown>(text, QueryBreakdown.TryParse),
            "INSERT" or "REPLACE" => ReadOrKeep<InsertBreakdown>(text, InsertBreakdown.TryParse),
            "UPDATE" => ReadOrKeep<UpdateBreakdown>(text, UpdateBreakdown.TryParse),
            "DELETE" => ReadOrKeep<DeleteBreakdown>(text, DeleteBreakdown.TryParse),
            "CREATE" => ReadOrKeep<TriggerBreakdown>(text, TriggerBreakdown.TryParse),
            "BEGIN" or "COMMIT" or "END" or "ROLLBACK" => ReadOrKeep<TransactionBreakdown>(text, TransactionBreakdown.TryParse),
            _ => new RawSqlBreakdown { RawSql = text },
        };
    }

    private static ISqlBreakdown ReadOrKeep<T>(string text, SqliteParsing.TryParser<T> tryParse)
        where T : ISqlBreakdown
        => tryParse(text, out var breakdown, out _) ? breakdown : new RawSqlBreakdown { RawSql = text };
}
