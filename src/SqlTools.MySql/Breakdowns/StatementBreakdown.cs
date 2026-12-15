using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.MySql;

namespace SqlTools.Breakdowns.MySql;

/// <summary>
/// Breaks down one MySQL statement by its first word (#178): SELECT and WITH as a <see cref="QueryBreakdown"/>,
/// INSERT, UPDATE and DELETE as theirs, BEGIN (with or without a label) as a <see cref="BlockBreakdown"/>, and CALL
/// as a <see cref="ProcedureBreakdown"/>. Anything else, such as SET, DECLARE, REPLACE or CREATE, or a statement
/// that doesn't parse, is kept as its text in a <see cref="RawSqlBreakdown"/>.
/// </summary>
public static class StatementBreakdown
{
    private delegate bool Attempt<T>(string sql, out T result);

    /// <summary>
    /// Breaks down <paramref name="statement"/>. Its <see cref="ISqlBreakdown.RawSql"/> is the statement as given, trimmed.
    /// </summary>
    /// <param name="statement">One statement, without the delimiter that ends it in a script.</param>
    /// <returns>The breakdown.</returns>
    public static ISqlBreakdown Parse(string statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var text = statement.Trim();
        var parsed = MySqlText.FirstWord(text) switch
        {
            "SELECT" or "WITH" => Read<QueryBreakdown>(text, QueryBreakdown.TryParse),
            "INSERT" => Read<InsertBreakdown>(text, InsertBreakdown.TryParse),
            "UPDATE" => Read<UpdateBreakdown>(text, UpdateBreakdown.TryParse),
            "DELETE" => Read<DeleteBreakdown>(text, DeleteBreakdown.TryParse),
            "BEGIN" => Read<BlockBreakdown>(text, BlockBreakdown.TryParse),
            "CALL" => Read<ProcedureBreakdown>(text, ProcedureBreakdown.TryParse),
            _ => null,
        };

        var breakdown = parsed ?? new RawSqlBreakdown();
        breakdown.RawSql = text;
        return breakdown;
    }

    private static ISqlBreakdown? Read<T>(string sql, Attempt<T> tryParse)
        where T : class, ISqlBreakdown
        => tryParse(sql, out var result) ? result : null;
}
