using System.Text.RegularExpressions;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>A CTE read from a query's WITH text. <c>Recursive</c> is the part that reads the CTE itself, with <c>Anchor</c> before it.</summary>
internal sealed record CteItem(string Name, List<string> Columns, string Body, string? Anchor, string? Recursive);

/// <summary>Reads the CTEs in the text after a query's WITH (#226): <c>a (x) AS (SELECT …), b AS (SELECT …)</c>.</summary>
internal sealed class CteReader
{
    private static readonly Regex Word = new(@"\G[\w$#@]+", RegexOptions.None, RegexDefaults.MatchTimeout);

    // What ends a FROM's tables, so a name after it is a column.
    private static readonly HashSet<string> EndsFrom =
        new(["SELECT", "WHERE", "ON", "USING", "GROUP", "HAVING", "ORDER", "WINDOW", "QUALIFY", "LIMIT"], StringComparer.OrdinalIgnoreCase);

    private readonly string _sql;
    private readonly SqlTextRules _rules;

    // The SQL with its strings, quoted names and comments blanked, and where each string or quoted name ends.
    private readonly string _code;
    private readonly Dictionary<int, int> _quoted;

    private CteReader(string sql, SqlTextRules rules)
    {
        _sql = sql;
        _rules = rules;
        _code = SqlUtils.CodeOnly(sql, rules);
        _quoted = SqlTextSpans.Find(sql, rules).Where(span => !span.IsComment).ToDictionary(span => span.Start, span => span.End);
    }

    /// <summary>The CTEs in order. One that can't be read is left out.</summary>
    internal static List<CteItem> Read(string? text, SqlTextRules rules)
        => string.IsNullOrWhiteSpace(text) ? [] : new CteReader(text, rules).ReadAll();

    private List<CteItem> ReadAll()
    {
        var ctes = new List<CteItem>();
        var at = AfterRecursive();
        while (at < _sql.Length)
        {
            if (ReadOne(ref at) is { } cte) ctes.Add(cte);
            at = AfterComma(at);
        }

        return ctes;
    }

    // Past a RECURSIVE before the first name. A CTE can have that name itself, as in recursive AS (…).
    private int AfterRecursive()
    {
        var at = 0;
        var first = ReadName(ref at);
        var next = at;
        return Is(first, "RECURSIVE") && ReadName(ref next) is { } second && !Is(second, "AS") ? at : 0;
    }

    private CteItem? ReadOne(ref int at)
    {
        if (ReadName(ref at) is not { } name) return null;

        var columns = IsOpen(ref at) ? ReadColumns(ref at) : [];

        // PostgreSQL has AS NOT MATERIALIZED.
        if (!Is(ReadName(ref at), "AS")) return null;
        while (ReadName(ref at) is not null)
        {
            // Up to the query's bracket.
        }

        if (!IsOpen(ref at)) return null;

        var close = Close(at);
        var body = _sql[(at + 1)..close].Trim();
        at = Math.Min(close + 1, _sql.Length);
        var (anchor, recursive) = new CteReader(body, _rules).SplitRecursive(name);
        return new CteItem(name, columns, body, anchor, recursive);
    }

    private List<string> ReadColumns(ref int at)
    {
        var columns = new List<string>();
        var close = Close(at);
        at++;
        while (at < close)
        {
            if (ReadName(ref at) is { } column) columns.Add(column);
            else at++;
        }

        at = Math.Min(close + 1, _sql.Length);
        return columns;
    }

    // The query before and after the UNION whose later part reads the CTE itself; nulls when none does.
    private (string? Anchor, string? Recursive) SplitRecursive(string name)
    {
        var unquoted = Unquoted(name);
        var depth = 0;
        (int Start, int End)? union = null;
        var inFrom = false;
        var afterTableMark = false;
        var at = 0;
        while (at < _sql.Length)
        {
            var start = at;
            if (ReadName(ref at) is not { } word)
            {
                if (at >= _sql.Length) break;

                var c = _code[at++];
                if (c == '(') depth++;
                if (c == ')') depth--;
                afterTableMark = inFrom && c is ',' or '(';
                continue;
            }

            if (Is(word, "UNION") && depth == 0)
            {
                union = (StartOfName(start), AfterSetQuantifier(at));
                inFrom = afterTableMark = false;
            }
            else if (Is(word, "FROM") || Is(word, "JOIN"))
            {
                inFrom = afterTableMark = true;
            }
            else if (EndsFrom.Contains(word))
            {
                inFrom = afterTableMark = false;
            }
            else
            {
                if (afterTableMark && union is { } found && Is(Unquoted(word), unquoted))
                {
                    return (_sql[..found.Start].Trim(), _sql[found.End..].Trim());
                }

                afterTableMark = false;
            }
        }

        return (null, null);
    }

    // Past the ALL or DISTINCT after a UNION.
    private int AfterSetQuantifier(int at)
    {
        var next = at;
        var word = ReadName(ref next);
        return Is(word, "ALL") || Is(word, "DISTINCT") ? next : at;
    }

    // The name or word at at, its quotes included, after any space and comments; null when there's none, with at on what's there.
    private string? ReadName(ref int at)
    {
        at = StartOfName(at);
        if (at >= _sql.Length) return null;

        var start = at;
        if (_quoted.TryGetValue(at, out var end))
        {
            at = end;
            return _sql[start..end];
        }

        var match = Word.Match(_code, at);
        at += match.Length;
        return match.Success ? match.Value : null;
    }

    private int StartOfName(int at)
    {
        while (at < _code.Length && char.IsWhiteSpace(_code[at]) && !_quoted.ContainsKey(at)) at++;
        return at;
    }

    private bool IsOpen(ref int at)
    {
        at = StartOfName(at);
        return at < _code.Length && _code[at] == '(';
    }

    // Where the bracket at open closes, or the end when it doesn't.
    private int Close(int open)
    {
        var depth = 0;
        for (var i = open; i < _code.Length; i++)
        {
            if (_code[i] == '(') depth++;
            if (_code[i] == ')' && --depth == 0) return i;
        }

        return _code.Length;
    }

    // After the next comma outside brackets, so past PostgreSQL's SEARCH and CYCLE too.
    private int AfterComma(int at)
    {
        var depth = 0;
        for (var i = at; i < _code.Length; i++)
        {
            if (_code[i] == '(') depth++;
            if (_code[i] == ')') depth--;
            if (_code[i] == ',' && depth == 0) return i + 1;
        }

        return _code.Length;
    }

    private static string Unquoted(string name) => name.Trim('[', ']', '"', '`');

    private static bool Is(string? word, string other) => string.Equals(word, other, StringComparison.OrdinalIgnoreCase);
}
