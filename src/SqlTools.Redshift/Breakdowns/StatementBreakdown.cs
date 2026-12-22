using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.Redshift;

/// <summary>
/// Breaks down one Redshift statement by its first word (#182): a query, an INSERT, UPDATE or DELETE, a CALL, a COPY,
/// an UNLOAD, a PL/pgSQL block, or a transaction's BEGIN, COMMIT, END or ROLLBACK. Anything else, such as CREATE,
/// MERGE, an assignment, RAISE or IF, or a statement that can't be read, such as an INSERT with RETURNING, is kept as
/// its text in a <see cref="RawSqlBreakdown"/>.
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
        var tokens = RedshiftText.Tokenize(sql);
        if (tokens.Count == 0) return new RawSqlBreakdown { RawSql = sql };

        // A label or declarations start a block.
        var word = tokens[0].Kind == RedshiftTokenKind.Label ? "BEGIN" : tokens[0].Text;
        ISqlBreakdown? breakdown = word switch
        {
            "SELECT" or "WITH" => Read<QueryBreakdown>(sql, QueryBreakdown.TryParse),
            "INSERT" => Read<InsertBreakdown>(sql, InsertBreakdown.TryParse),
            "UPDATE" => Read<UpdateBreakdown>(sql, UpdateBreakdown.TryParse),
            "DELETE" => Read<DeleteBreakdown>(sql, DeleteBreakdown.TryParse),
            "CALL" => Read<ProcedureBreakdown>(sql, ProcedureBreakdown.TryParse),
            "COPY" => Read<CopyBreakdown>(sql, CopyBreakdown.TryParse),
            "UNLOAD" => Read<UnloadBreakdown>(sql, UnloadBreakdown.TryParse),
            "BEGIN" or "DECLARE" => Read<BlockBreakdown>(sql, BlockBreakdown.TryParse)
                ?? Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            "START" or "COMMIT" or "END" or "ROLLBACK" or "ABORT" => Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            _ => null,
        };
        return breakdown ?? new RawSqlBreakdown { RawSql = sql };
    }

    private static ISqlBreakdown? Read<T>(string sql, RedshiftParsing.Attempt<T> attempt)
        where T : ISqlBreakdown
        => attempt(sql, out var breakdown, out _) ? breakdown : null;
}
