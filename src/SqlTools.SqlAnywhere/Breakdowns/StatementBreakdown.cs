using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.SqlAnywhere;

namespace SqlTools.Breakdowns.SqlAnywhere;

/// <summary>
/// Breaks down one SQL Anywhere statement by its first word (#184): a query, an INSERT, UPDATE or DELETE, a CALL or
/// (in Transact-SQL) an EXEC, a <c>BEGIN ... END</c> block, or a transaction's BEGIN TRAN, COMMIT, ROLLBACK,
/// SAVEPOINT, RELEASE SAVEPOINT or SAVE TRAN. Anything else, such as DECLARE, SET, IF, a loop, MESSAGE, PRINT, CREATE
/// or MERGE, or a statement that can't be read, is kept as its text in a <see cref="RawSqlBreakdown"/>.
/// </summary>
public static class StatementBreakdown
{
    /// <summary>
    /// Breaks down <paramref name="statement"/>. Its <see cref="ISqlBreakdown.RawSql"/> is the statement as given, trimmed.
    /// </summary>
    /// <param name="statement">One statement.</param>
    /// <param name="syntax">The dialect it's written in: Watcom SQL, the default, or Transact-SQL.</param>
    /// <returns>The breakdown.</returns>
    public static ISqlBreakdown Parse(string statement, SqlAnywhereSyntax syntax = SqlAnywhereSyntax.Watcom)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var sql = statement.Trim();
        var tokens = SaText.Tokenize(sql);
        if (tokens.Count == 0) return new RawSqlBreakdown { RawSql = sql };

        ISqlBreakdown? breakdown = tokens[0].Text switch
        {
            "SELECT" or "WITH" => Read<QueryBreakdown>(sql, syntax, QueryBreakdown.TryParse),
            "INSERT" => Read<InsertBreakdown>(sql, syntax, InsertBreakdown.TryParse),
            "UPDATE" => Read<UpdateBreakdown>(sql, syntax, UpdateBreakdown.TryParse),
            "DELETE" => Read<DeleteBreakdown>(sql, syntax, DeleteBreakdown.TryParse),
            "CALL" or "EXEC" or "EXECUTE" => Read<ProcedureBreakdown>(sql, syntax, ProcedureBreakdown.TryParse),
            "BEGIN" => Read<BlockBreakdown>(sql, syntax, BlockBreakdown.TryParse) ?? Read<TransactionBreakdown>(sql, syntax, TransactionBreakdown.TryParse),
            "COMMIT" or "ROLLBACK" or "SAVE" or "SAVEPOINT" or "RELEASE" => Read<TransactionBreakdown>(sql, syntax, TransactionBreakdown.TryParse),
            _ => null,
        };
        return breakdown ?? new RawSqlBreakdown { RawSql = sql };
    }

    private static ISqlBreakdown? Read<T>(string sql, SqlAnywhereSyntax syntax, SaParsing.Attempt<T> attempt)
        where T : ISqlBreakdown
        => attempt(sql, syntax, out var breakdown, out _) ? breakdown : null;
}
