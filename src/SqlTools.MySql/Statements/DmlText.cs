namespace SqlTools.Statements.MySql;

/// <summary>The parts of a MySQL INSERT: <c>INSERT [modifiers] [INTO] table [(columns)] VALUES (row), ... [ON DUPLICATE KEY UPDATE ...]</c>.</summary>
internal sealed record InsertParts(string Modifiers, string Table, string Columns, List<string> Rows, string OnDuplicateKeyUpdate);

/// <summary>The parts of a MySQL UPDATE or DELETE after its table: the WHERE, ORDER BY and LIMIT text, each empty when there's none.</summary>
internal sealed record DmlTail(string Where, string OrderBy, string Limit);

/// <summary>The parts of a MySQL UPDATE: <c>UPDATE [modifiers] tables SET assignments</c> and its tail.</summary>
internal sealed record UpdateParts(string Modifiers, string Tables, string Assignments, DmlTail Tail);

/// <summary>The parts of a MySQL DELETE: <c>DELETE [modifiers and targets] FROM tables</c> and its tail.</summary>
internal sealed record DeleteParts(string Targets, string Tables, DmlTail Tail);

/// <summary>
/// Splits MySQL's INSERT, UPDATE and DELETE into their parts (#178), at the statement's own keywords and brackets,
/// so a keyword, bracket or comma in a string, a backtick name or a subquery stays in its part.
/// </summary>
internal static class DmlText
{
    private const string InsertFormat = "Could not parse INSERT statement. Expected format: INSERT [IGNORE] [INTO] table [(columns)] VALUES (values)[, (values)] [ON DUPLICATE KEY UPDATE ...]";
    private const string UpdateFormat = "Could not parse UPDATE statement. Expected format: UPDATE [IGNORE] table SET column = value [WHERE condition] [ORDER BY ...] [LIMIT n]";
    private const string DeleteFormat = "Could not parse DELETE statement. Expected format: DELETE [targets] FROM table [WHERE condition] [ORDER BY ...] [LIMIT n]";

    private static readonly HashSet<string> InsertModifiers = new(StringComparer.Ordinal) { "LOW_PRIORITY", "DELAYED", "HIGH_PRIORITY", "IGNORE" };
    private static readonly HashSet<string> UpdateModifiers = new(StringComparer.Ordinal) { "LOW_PRIORITY", "IGNORE" };
    private static readonly string[] OnDuplicateKeyUpdate = ["ON", "DUPLICATE", "KEY", "UPDATE"];

    /// <summary>
    /// Splits <c>INSERT [modifiers] [INTO] table [(columns)] VALUES|VALUE (row)[, (row)] [ON DUPLICATE KEY UPDATE assignments]</c>,
    /// or the same after another <paramref name="verb"/>, such as REPLACE.
    /// </summary>
    internal static bool TrySplitInsert(string sql, out InsertParts? parts, out string errorMessage, string verb = "INSERT")
    {
        parts = null;
        errorMessage = InsertFormat;
        var tokens = MySqlText.Tokenize(sql);
        var k = MySqlText.IndexOfWord(tokens, verb, 0) + 1;
        if (k == 0) return false;

        var modifiers = ReadModifiers(tokens, ref k, InsertModifiers);
        if (k < tokens.Count && tokens[k].Is("INTO")) k++;

        var head = tokens.FindIndex(k, token => token.Kind == MySqlTokenKind.Open || IsValues(token));
        if (head < 0) return false;

        var table = sql[tokens[k - 1].End..tokens[head].Start].Trim();
        var (values, columns) = ReadColumns(sql, tokens, head);
        if (table.Length == 0 || values < 0 || values >= tokens.Count || !IsValues(tokens[values])) return false;

        var rows = ReadRows(sql, tokens, values + 1, out var next);
        if (rows.Count == 0 || !TryReadOnDuplicateKeyUpdate(sql, tokens, next, out var onDuplicate)) return false;

        parts = new InsertParts(modifiers, table, columns, rows, onDuplicate);
        errorMessage = null!;
        return true;
    }

    /// <summary>
    /// Splits <c>UPDATE [LOW_PRIORITY] [IGNORE] tables SET assignments [WHERE condition] [ORDER BY ...] [LIMIT n]</c>.
    /// The tables may be a join, as in a multiple-table UPDATE.
    /// </summary>
    internal static bool TrySplitUpdate(string sql, out UpdateParts? parts, out string errorMessage)
    {
        parts = null;
        errorMessage = UpdateFormat;
        var tokens = MySqlText.Tokenize(sql);
        var k = MySqlText.IndexOfWord(tokens, "UPDATE", 0) + 1;
        if (k == 0) return false;

        var modifiers = ReadModifiers(tokens, ref k, UpdateModifiers);
        var set = MySqlText.IndexOfWord(tokens, "SET", k);
        if (set < 0) return false;

        var tables = sql[tokens[k - 1].End..tokens[set].Start].Trim();
        var (assignments, tail) = SplitTail(sql, tokens, set);
        if (tables.Length == 0 || assignments.Length == 0) return false;

        parts = new UpdateParts(modifiers, tables, assignments, tail);
        errorMessage = null!;
        return true;
    }

    /// <summary>
    /// Splits <c>DELETE [modifiers] [targets] FROM tables [WHERE condition] [ORDER BY ...] [LIMIT n]</c>. The targets
    /// are those of a multiple-table DELETE, kept as text with the modifiers.
    /// </summary>
    internal static bool TrySplitDelete(string sql, out DeleteParts? parts, out string errorMessage)
    {
        parts = null;
        errorMessage = DeleteFormat;
        var tokens = MySqlText.Tokenize(sql);
        var delete = MySqlText.IndexOfWord(tokens, "DELETE", 0);
        var from = delete < 0 ? -1 : MySqlText.IndexOfWord(tokens, "FROM", delete + 1);
        if (from < 0) return false;

        var targets = sql[tokens[delete].End..tokens[from].Start].Trim();
        var (tables, tail) = SplitTail(sql, tokens, from);
        if (tables.Length == 0) return false;

        parts = new DeleteParts(targets, tables, tail);
        errorMessage = null!;
        return true;
    }

    // The words from k on that are modifiers, joined; k moves past them.
    private static string ReadModifiers(List<MySqlToken> tokens, ref int k, HashSet<string> modifiers)
    {
        var start = k;
        while (k < tokens.Count && tokens[k].Kind == MySqlTokenKind.Word && modifiers.Contains(tokens[k].Text)) k++;
        return string.Join(' ', tokens.GetRange(start, k - start).Select(token => token.Text));
    }

    // The column list when the token at head is its bracket, and the token after it, where VALUES should be; -1 when it isn't closed.
    private static (int Next, string Columns) ReadColumns(string sql, List<MySqlToken> tokens, int head)
    {
        if (tokens[head].Kind != MySqlTokenKind.Open) return (head, string.Empty);

        var close = MySqlText.Closing(tokens, head);
        return close < 0 ? (-1, string.Empty) : (close + 1, Inside(sql, tokens, head, close));
    }

    private static bool IsValues(MySqlToken token) => token.Is("VALUES") || token.Is("VALUE");

    // The rows of a VALUES list from token k on: each (row), separated by commas. next is the token after the last row.
    private static List<string> ReadRows(string sql, List<MySqlToken> tokens, int k, out int next)
    {
        var rows = new List<string>();
        next = k;
        while (next < tokens.Count && tokens[next].Kind == MySqlTokenKind.Open)
        {
            var close = MySqlText.Closing(tokens, next);
            if (close < 0) return [];

            rows.Add(Inside(sql, tokens, next, close));
            next = close + 1;
            if (next >= tokens.Count || tokens[next].Kind != MySqlTokenKind.Comma) break;
            next++;
        }

        return rows;
    }

    // Nothing after the rows, or ON DUPLICATE KEY UPDATE and its assignments.
    private static bool TryReadOnDuplicateKeyUpdate(string sql, List<MySqlToken> tokens, int k, out string assignments)
    {
        assignments = string.Empty;
        if (k >= tokens.Count) return true;

        var isClause = k + OnDuplicateKeyUpdate.Length <= tokens.Count
            && OnDuplicateKeyUpdate.Select((word, n) => tokens[k + n].Is(word)).All(matches => matches);
        if (!isClause) return false;

        assignments = sql[tokens[k + OnDuplicateKeyUpdate.Length - 1].End..].Trim();
        return assignments.Length > 0;
    }

    // The text after the keyword at token k, up to the first of WHERE, ORDER BY and LIMIT outside brackets; and those three.
    private static (string Body, DmlTail Tail) SplitTail(string sql, List<MySqlToken> tokens, int k)
    {
        var where = Position(tokens, MySqlText.IndexOfWord(tokens, "WHERE", k + 1));
        var order = OrderByPosition(tokens, k + 1);
        var limit = Position(tokens, MySqlText.IndexOfWord(tokens, "LIMIT", k + 1));

        var body = Between(sql, tokens[k].End, where.Start, order.Start, limit.Start);
        var tail = new DmlTail(
            where.Start < 0 ? string.Empty : Between(sql, where.End, order.Start, limit.Start),
            order.Start < 0 ? string.Empty : Between(sql, order.End, limit.Start),
            limit.Start < 0 ? string.Empty : Between(sql, limit.End));
        return (body, tail);
    }

    // Where ORDER BY starts and where its text does, or -1s.
    private static (int Start, int End) OrderByPosition(List<MySqlToken> tokens, int from)
    {
        var order = MySqlText.IndexOfWord(tokens, "ORDER", from);
        return order >= 0 && order + 1 < tokens.Count && tokens[order + 1].Is("BY")
            ? (tokens[order].Start, tokens[order + 1].End)
            : (-1, -1);
    }

    // Where the keyword at token k starts and ends, or -1s when k is -1.
    private static (int Start, int End) Position(List<MySqlToken> tokens, int k)
        => k < 0 ? (-1, -1) : (tokens[k].Start, tokens[k].End);

    // The text from start to the first of ends that is there, trimmed.
    private static string Between(string sql, int start, params int[] ends)
        => sql[start..ends.Where(end => end >= start).DefaultIfEmpty(sql.Length).Min()].Trim();

    // The text inside the brackets at tokens open and close.
    private static string Inside(string sql, List<MySqlToken> tokens, int open, int close)
        => sql[tokens[open].End..tokens[close].Start].Trim();
}
