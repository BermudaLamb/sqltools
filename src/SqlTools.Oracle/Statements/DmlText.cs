using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.Oracle;

/// <summary>
/// Splits Oracle's INSERT, UPDATE and DELETE into their parts (#170), at the statement's own keywords and
/// brackets, so a keyword, bracket or comma in a string, a quoted name or a subquery stays in its part.
/// </summary>
internal static class DmlText
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    private const string InsertFormat = "Could not parse INSERT statement. Expected format: INSERT INTO table (columns) VALUES (values)";
    private const string UpdateFormat = "Could not parse UPDATE statement. Expected format: UPDATE table [alias] SET column = value [WHERE condition]";
    private const string DeleteFormat = "Could not parse DELETE statement. Expected format: DELETE [FROM] table [alias] [WHERE condition]";

    // The table may be "quoted", schema-qualified, or both: hr."Employees".
    private static readonly Regex InsertHead = new(@"^\s*INSERT\s+INTO\s+(?<table>(?:""[^""]*""|[^\s(""])+)\s*\(", Options, RegexDefaults.MatchTimeout);
    private static readonly Regex ValuesHead = new(@"\G\s*VALUES\s*\(", Options, RegexDefaults.MatchTimeout);
    private static readonly Regex OptionalFrom = new(@"\G\s*FROM\b", Options, RegexDefaults.MatchTimeout);

    /// <summary>Splits <c>INSERT INTO table (columns) VALUES (values)</c>.</summary>
    internal static bool TrySplitInsert(string sql, out string table, out string columns, out string values, out string errorMessage)
    {
        table = columns = values = string.Empty;
        errorMessage = InsertFormat;

        var head = InsertHead.Match(sql);
        if (!head.Success) return false;

        var columnsOpen = head.Index + head.Length - 1;
        var columnsClose = PlSqlText.ClosingParenthesis(sql, columnsOpen);
        var valuesOpen = columnsClose < 0 ? -1 : OpeningAfter(ValuesHead, sql, columnsClose + 1);
        var valuesClose = valuesOpen < 0 ? -1 : PlSqlText.ClosingParenthesis(sql, valuesOpen);
        if (valuesClose < 0 || !string.IsNullOrWhiteSpace(sql[(valuesClose + 1)..])) return false;

        table = head.Groups["table"].Value;
        columns = sql[(columnsOpen + 1)..columnsClose].Trim();
        values = sql[(valuesOpen + 1)..valuesClose].Trim();
        errorMessage = null!;
        return true;
    }

    /// <summary>
    /// Splits <c>UPDATE table [alias] SET assignments [WHERE condition]</c>. Oracle has no UPDATE ... FROM, so
    /// everything between SET and WHERE is the assignments.
    /// </summary>
    internal static bool TrySplitUpdate(string sql, out string table, out string assignments, out string where, out string errorMessage)
    {
        table = assignments = where = string.Empty;
        errorMessage = UpdateFormat;

        var update = TopLevelSql.IndexOfKeyword(sql, "UPDATE");
        var set = update < 0 ? -1 : TopLevelSql.IndexOfKeyword(sql, "SET", update + "UPDATE".Length);
        if (set < 0) return false;

        var whereAt = TopLevelSql.IndexOfKeyword(sql, "WHERE", set + "SET".Length);
        var target = sql[(update + "UPDATE".Length)..set].Trim();
        var changes = sql[(set + "SET".Length)..(whereAt < 0 ? sql.Length : whereAt)].Trim();
        if (target.Length == 0 || changes.Length == 0) return false;

        table = target;
        assignments = changes;
        where = whereAt < 0 ? string.Empty : sql[(whereAt + "WHERE".Length)..].Trim();
        errorMessage = null!;
        return true;
    }

    /// <summary>Splits <c>DELETE [FROM] table [alias] [WHERE condition]</c>; Oracle's FROM is optional.</summary>
    internal static bool TrySplitDelete(string sql, out string table, out string where, out string errorMessage)
    {
        table = where = string.Empty;
        errorMessage = DeleteFormat;

        var delete = TopLevelSql.IndexOfKeyword(sql, "DELETE");
        if (delete < 0) return false;

        var afterDelete = delete + "DELETE".Length;
        var from = OptionalFrom.Match(sql, afterDelete);
        var tableStart = from.Success ? afterDelete + from.Length : afterDelete;
        var whereAt = TopLevelSql.IndexOfKeyword(sql, "WHERE", tableStart);
        var target = sql[tableStart..(whereAt < 0 ? sql.Length : whereAt)].Trim();
        if (target.Length == 0) return false;

        table = target;
        where = whereAt < 0 ? string.Empty : sql[(whereAt + "WHERE".Length)..].Trim();
        errorMessage = null!;
        return true;
    }

    // The ( that head ends with, when head matches at start; otherwise -1.
    private static int OpeningAfter(Regex head, string sql, int start)
    {
        var match = head.Match(sql, start);
        return match.Success ? match.Index + match.Length - 1 : -1;
    }
}
