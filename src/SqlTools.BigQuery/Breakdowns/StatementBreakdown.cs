using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.BigQuery;

namespace SqlTools.Breakdowns.BigQuery;

/// <summary>
/// Breaks down one BigQuery statement by its first word (#181): a query, an INSERT, UPDATE or DELETE, a CALL, a block,
/// or a transaction's BEGIN, COMMIT or ROLLBACK. Anything else, such as DECLARE, SET, IF, a loop, EXECUTE IMMEDIATE,
/// MERGE or CREATE, or a statement that can't be read, is kept as its text in a <see cref="RawSqlBreakdown"/>.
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
        var sql = statement.Trim();
        var tokens = BigQueryText.Tokenize(sql);
        if (tokens.Count == 0) return new RawSqlBreakdown { RawSql = sql };

        // A label starts a block or a loop.
        var isLabelled = tokens.Count > 1 && tokens[1].Kind == BigQueryTokenKind.Colon;
        ISqlBreakdown? breakdown = (isLabelled ? "BEGIN" : tokens[0].Text) switch
        {
            "SELECT" or "WITH" => Read<QueryBreakdown>(sql, QueryBreakdown.TryParse),
            "INSERT" => Read<InsertBreakdown>(sql, InsertBreakdown.TryParse),
            "UPDATE" => Read<UpdateBreakdown>(sql, UpdateBreakdown.TryParse),
            "DELETE" => Read<DeleteBreakdown>(sql, DeleteBreakdown.TryParse),
            "CALL" => Read<ProcedureBreakdown>(sql, ProcedureBreakdown.TryParse),
            "BEGIN" => Read<BlockBreakdown>(sql, BlockBreakdown.TryParse) ?? Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            "COMMIT" or "ROLLBACK" => Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            _ => null,
        };
        return breakdown ?? new RawSqlBreakdown { RawSql = sql };
    }

    private static ISqlBreakdown? Read<T>(string sql, BigQueryParsing.Attempt<T> attempt)
        where T : ISqlBreakdown
        => attempt(sql, out var breakdown, out _) ? breakdown : null;
}
