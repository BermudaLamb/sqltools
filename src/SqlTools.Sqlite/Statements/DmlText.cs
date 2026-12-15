using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.Sqlite;

/// <summary>The parts of an INSERT: its values are in <c>Rows</c>, or its SELECT in <c>Query</c>.</summary>
internal sealed record InsertParts(
    string? Action, string Table, string Columns, List<string> Rows, string Query, string Upsert, string Returning);

/// <summary>The parts of an UPDATE.</summary>
internal sealed record UpdateParts(string? Action, string Table, string Assignments, string From, string Where, string Returning);

/// <summary>The parts of a DELETE.</summary>
internal sealed record DeleteParts(string Table, string Where, string Returning);

/// <summary>
/// Splits SQLite's INSERT, UPDATE and DELETE into their parts (#180), at the statement's own keywords, so a
/// keyword, bracket or comma in a string, a quoted name or a subquery stays in its part. A part the statement
/// doesn't have is empty. Each method gives null for a statement it can't split.
/// </summary>
internal static class DmlText
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
    private const string OrAction = @"(?:\s+OR\s+(?<action>REPLACE|IGNORE|ABORT|FAIL|ROLLBACK))?";

    // Comments before the statement; they go with its table, so they're written back.
    private const string Lead = @"^(?<lead>(?:\s|--[^\n]*(?:\n|$)|/\*.*?\*/)*)";

    // REPLACE INTO is short for INSERT OR REPLACE INTO.
    private static readonly Regex InsertHead = new(Lead + @"(?:INSERT" + OrAction + @"|(?<action>REPLACE))\s+INTO\b", Options, RegexDefaults.MatchTimeout);
    private static readonly Regex UpdateHead = new(Lead + @"UPDATE\b" + OrAction, Options, RegexDefaults.MatchTimeout);
    private static readonly Regex DeleteHead = new(Lead + @"DELETE\s+FROM\b", Options, RegexDefaults.MatchTimeout);

    /// <summary>
    /// Splits <c>INSERT [OR action] INTO table [(columns)] VALUES (row), (row) | SELECT ... [ON CONFLICT ...] [RETURNING ...]</c>.
    /// </summary>
    internal static InsertParts? SplitInsert(string sql)
    {
        var head = InsertHead.Match(sql);
        if (!head.Success) return null;

        var tokens = SqliteText.Tokenize(sql);
        var (returningAt, returningStart) = Find(tokens, "RETURNING", head.Length, sql.Length);
        var conflictAt = OnConflictIndex(tokens, returningStart);
        var end = conflictAt < 0 ? returningStart : tokens[conflictAt].Start;

        // The table's name ends at its columns or at the source.
        var next = tokens.FindIndex(token => token.Start >= head.Length && token.Start < end && (token.Kind == SqliteTokenKind.Open || IsSource(token)));
        if (next < 0) return null;

        var table = Table(head, sql[head.Length..tokens[next].Start]);
        var columns = string.Empty;
        if (tokens[next].Kind == SqliteTokenKind.Open)
        {
            var close = SqliteText.ClosingIndex(tokens, next);
            if (close < 0) return null;
            columns = sql[tokens[next].End..tokens[close].Start].Trim();
            next = close + 1;
        }

        if (table.Length == 0 || !TryReadSource(sql, tokens, next, end, out var rows, out var query)) return null;

        // ON and CONFLICT are two words; the clause's text starts after the second.
        var upsert = conflictAt < 0 ? string.Empty : TextAfter(sql, tokens, conflictAt + 1, returningStart);
        return new InsertParts(Action(head), table, columns, rows, query, upsert, TextAfter(sql, tokens, returningAt, sql.Length));
    }

    /// <summary>
    /// Splits <c>UPDATE [OR action] table SET assignments [FROM tables] [WHERE condition] [RETURNING ...]</c>.
    /// </summary>
    internal static UpdateParts? SplitUpdate(string sql)
    {
        var head = UpdateHead.Match(sql);
        if (!head.Success) return null;

        var tokens = SqliteText.Tokenize(sql);
        var (returningAt, returningStart) = Find(tokens, "RETURNING", head.Length, sql.Length);
        var (setAt, setStart) = Find(tokens, "SET", head.Length, returningStart);
        if (setAt < 0) return null;

        var (whereAt, whereStart) = Find(tokens, "WHERE", setStart, returningStart);
        var (fromAt, fromStart) = Find(tokens, "FROM", setStart, whereStart);
        var table = Table(head, sql[head.Length..setStart]);
        var assignments = TextAfter(sql, tokens, setAt, fromStart);
        if (table.Length == 0 || assignments.Length == 0) return null;

        return new UpdateParts(
            Action(head),
            table,
            assignments,
            TextAfter(sql, tokens, fromAt, whereStart),
            TextAfter(sql, tokens, whereAt, returningStart),
            TextAfter(sql, tokens, returningAt, sql.Length));
    }

    /// <summary>Splits <c>DELETE FROM table [WHERE condition] [RETURNING ...]</c>.</summary>
    internal static DeleteParts? SplitDelete(string sql)
    {
        var head = DeleteHead.Match(sql);
        if (!head.Success) return null;

        var tokens = SqliteText.Tokenize(sql);
        var (returningAt, returningStart) = Find(tokens, "RETURNING", head.Length, sql.Length);
        var (whereAt, whereStart) = Find(tokens, "WHERE", head.Length, returningStart);
        var table = Table(head, sql[head.Length..whereStart]);
        return table.Length == 0
            ? null
            : new DeleteParts(table, TextAfter(sql, tokens, whereAt, returningStart), TextAfter(sql, tokens, returningAt, sql.Length));
    }

    // The statement's own word between from and end: its index in tokens, and where it starts. -1 and end when there's none.
    private static (int At, int Start) Find(List<SqliteToken> tokens, string word, int from, int end)
    {
        var at = SqliteText.IndexOfWord(tokens, word, from, end);
        return (at, at < 0 ? end : tokens[at].Start);
    }

    // The text after the token at index at, up to end; empty when there's no such token.
    private static string TextAfter(string sql, List<SqliteToken> tokens, int at, int end)
        => at < 0 ? string.Empty : sql[tokens[at].End..end].Trim();

    // The table, after the comments before the statement; empty when there's no table.
    private static string Table(Match head, string text)
        => SqliteText.HasCode(text) ? head.Groups["lead"].Value + text.Trim() : string.Empty;

    private static string? Action(Match head)
        => head.Groups["action"].Success ? head.Groups["action"].Value.ToUpperInvariant() : null;

    // The first ON CONFLICT: a join's ON isn't followed by CONFLICT.
    private static int OnConflictIndex(List<SqliteToken> tokens, int end)
    {
        for (var k = 0; k + 1 < tokens.Count; k++)
        {
            if (tokens[k].Start < end && tokens[k].Depth == 0 && tokens[k].Is("ON") && tokens[k + 1].Is("CONFLICT")) return k;
        }

        return -1;
    }

    private static bool IsSource(SqliteToken token) => token.Is("VALUES") || token.Is("SELECT") || token.Is("WITH");

    // The rows of VALUES, or a SELECT's text, from the token at next up to end; false when it's neither.
    private static bool TryReadSource(string sql, List<SqliteToken> tokens, int next, int end, out List<string> rows, out string query)
    {
        rows = [];
        query = string.Empty;
        if (next >= tokens.Count || tokens[next].Start >= end || !IsSource(tokens[next])) return false;
        if (!tokens[next].Is("VALUES"))
        {
            query = sql[tokens[next].Start..end].Trim();
            return true;
        }

        for (var k = next + 1; k < tokens.Count && tokens[k].Start < end; k++)
        {
            if (tokens[k].Kind != SqliteTokenKind.Open || tokens[k].Depth > 0) continue;
            var close = SqliteText.ClosingIndex(tokens, k);
            if (close < 0) return false;
            rows.Add(sql[tokens[k].End..tokens[close].Start].Trim());
        }

        return rows.Count > 0;
    }
}
