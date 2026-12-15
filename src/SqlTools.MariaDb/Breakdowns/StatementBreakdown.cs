using SqlTools.SqlBreakdown.Interfaces;
using Shared = SqlTools.Breakdowns.MySql.StatementBreakdown;

namespace SqlTools.Breakdowns.MariaDb;

/// <summary>
/// Breaks down one MariaDB statement by its first word (#179): SELECT and WITH as a <see cref="QueryBreakdown"/>,
/// INSERT and REPLACE as an <see cref="InsertBreakdown"/>, UPDATE and DELETE as theirs, BEGIN (with or without a label)
/// as a <see cref="BlockBreakdown"/>, CALL as a <see cref="ProcedureBreakdown"/>, and SET STATEMENT as a
/// <see cref="SetStatementBreakdown"/>. Anything else, such as another SET, DECLARE or CREATE SEQUENCE, or a statement
/// that doesn't parse, is kept as its text.
/// </summary>
public static class StatementBreakdown
{
    /// <summary>
    /// Breaks down <paramref name="statement"/>. Its <see cref="ISqlBreakdown.RawSql"/> is the statement as given, trimmed.
    /// </summary>
    /// <param name="statement">One statement, without the delimiter that ends it in a script.</param>
    /// <returns>The breakdown.</returns>
    public static ISqlBreakdown Parse(string statement)
        => Shared.ParseWith(statement, (word, text) => word switch
        {
            "SET" => Shared.Read<SetStatementBreakdown>(text, SetStatementBreakdown.TryParse),
            "BEGIN" => Shared.Read<BlockBreakdown>(text, BlockBreakdown.TryParse),
            "SELECT" or "WITH" => Shared.Read<QueryBreakdown>(text, QueryBreakdown.TryParse),
            "INSERT" or "REPLACE" => Shared.Read<InsertBreakdown>(text, InsertBreakdown.TryParse),
            "DELETE" => Shared.Read<DeleteBreakdown>(text, DeleteBreakdown.TryParse),
            "UPDATE" => Shared.Read<UpdateBreakdown>(text, UpdateBreakdown.TryParse),
            "CALL" => Shared.Read<ProcedureBreakdown>(text, ProcedureBreakdown.TryParse),
            _ => null,
        });
}
