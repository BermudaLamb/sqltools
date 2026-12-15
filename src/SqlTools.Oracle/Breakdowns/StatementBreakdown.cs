using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.Statements.Oracle;

namespace SqlTools.Breakdowns.Oracle;

/// <summary>
/// Breaks down one Oracle statement by its first word (#170): SELECT and WITH as a <see cref="QueryBreakdown"/>,
/// INSERT, UPDATE and DELETE as theirs, BEGIN and DECLARE as a <see cref="BlockBreakdown"/>, and CALL, EXEC and
/// EXECUTE as a <see cref="ProcedureBreakdown"/>. Anything else, or a statement that doesn't parse, is kept as
/// its text in a <see cref="RawSqlBreakdown"/>.
/// </summary>
public static class StatementBreakdown
{
    /// <summary>
    /// Breaks down <paramref name="statement"/>. Its <see cref="ISqlBreakdown.RawSql"/> is the statement as given, trimmed.
    /// </summary>
    /// <param name="statement">One statement, without the <c>;</c> or <c>/</c> that ends it in a script.</param>
    /// <returns>The breakdown.</returns>
    public static ISqlBreakdown Parse(string statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var text = statement.Trim();
        var parsed = PlSqlText.FirstWord(text) switch
        {
            "SELECT" or "WITH" => Query(text),
            "INSERT" => Insert(text),
            "UPDATE" => Update(text),
            "DELETE" => Delete(text),
            "BEGIN" or "DECLARE" => Block(text),
            "CALL" or "EXEC" or "EXECUTE" => Procedure(text),
            _ => null,
        };

        var breakdown = parsed ?? new RawSqlBreakdown();
        breakdown.RawSql = text;
        return breakdown;
    }

    private static ISqlBreakdown? Query(string sql) => QueryBreakdown.TryParse(sql, out var result) ? result : null;

    private static ISqlBreakdown? Insert(string sql) => InsertBreakdown.TryParse(sql, out var result) ? result : null;

    private static ISqlBreakdown? Update(string sql) => UpdateBreakdown.TryParse(sql, out var result) ? result : null;

    private static ISqlBreakdown? Delete(string sql) => DeleteBreakdown.TryParse(sql, out var result) ? result : null;

    private static ISqlBreakdown? Block(string sql) => BlockBreakdown.TryParse(sql, out var result, out _) ? result : null;

    private static ISqlBreakdown? Procedure(string sql) => ProcedureBreakdown.TryParse(sql, out var result) ? result : null;
}
