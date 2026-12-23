using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.SapAse;

namespace SqlTools.Breakdowns.SapAse;

/// <summary>
/// Breaks down one SAP ASE statement by its first word (#183): a query, an INSERT, UPDATE or DELETE, an EXEC, a
/// <c>BEGIN ... END</c> block, or a transaction's BEGIN TRAN, COMMIT, ROLLBACK or SAVE TRAN. Anything else, such as
/// DECLARE, <c>SET ROWCOUNT n</c>, IF, WHILE, PRINT, CREATE or MERGE, or a statement that can't be read, such as a
/// query with a CTE, is kept as its text in a <see cref="RawSqlBreakdown"/>.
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
        var tokens = AseText.Tokenize(sql);
        if (tokens.Count == 0) return new RawSqlBreakdown { RawSql = sql };

        ISqlBreakdown? breakdown = tokens[0].Text switch
        {
            "SELECT" => Read<QueryBreakdown>(sql, QueryBreakdown.TryParse),
            "INSERT" => Read<InsertBreakdown>(sql, InsertBreakdown.TryParse),
            "UPDATE" => Read<UpdateBreakdown>(sql, UpdateBreakdown.TryParse),
            "DELETE" => Read<DeleteBreakdown>(sql, DeleteBreakdown.TryParse),
            "EXEC" or "EXECUTE" => Read<ProcedureBreakdown>(sql, ProcedureBreakdown.TryParse),
            "BEGIN" => Read<BlockBreakdown>(sql, BlockBreakdown.TryParse) ?? Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            "COMMIT" or "ROLLBACK" or "SAVE" => Read<TransactionBreakdown>(sql, TransactionBreakdown.TryParse),
            _ => null,
        };
        return breakdown ?? new RawSqlBreakdown { RawSql = sql };
    }

    private static ISqlBreakdown? Read<T>(string sql, AseParsing.Attempt<T> attempt)
        where T : ISqlBreakdown
        => attempt(sql, out var breakdown, out _) ? breakdown : null;
}
