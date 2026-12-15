using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;
using SqlTools.Statements.MySql;

namespace SqlTools.Statements.MariaDb;

/// <summary>
/// A query's text split at the clauses MySQL's reader doesn't know: the select, the set operations after it, the
/// ORDER BY, the paging, the row count of ROWS EXAMINED and the lock, each empty when there's none.
/// </summary>
internal sealed record QueryParts(string Select, string SetOperation, string OrderBy, string Paging, string RowsExamined, string Lock);

/// <summary>
/// Splits off what MariaDB has and MySQL doesn't (#179), at keywords outside brackets, strings, names and comments,
/// so that the rest can be read as MySQL's.
/// </summary>
internal static class MariaDbText
{
    private const string Limit = "LIMIT";

    // [OFFSET n ROWS] [FETCH FIRST|NEXT [n] ROWS ONLY|WITH TIES], with at least one of them. A count is one word.
    private static readonly Regex OffsetFetch = new(
        @"^(?=\S)(?:OFFSET\s+(?<offset>\S+)\s+ROWS?\b)?\s*(?<fetch>FETCH\s+(?:FIRST|NEXT)(?:\s+(?<count>\S+))?\s+ROWS?\s+(?:ONLY|(?<ties>WITH\s+TIES)))?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

    private delegate bool TokenMatch(List<MySqlToken> tokens, int k);

    /// <summary>
    /// Splits a query without its WITH. The set operations run from the first UNION, INTERSECT or EXCEPT to the
    /// ORDER BY, paging or lock after the last one, which are the whole query's.
    /// </summary>
    internal static QueryParts SplitQuery(string sql)
    {
        var tokens = MySqlText.Tokenize(sql);
        var first = Find(tokens, 0, IsSetOperator);
        var last = first;
        for (var next = first; next >= 0; next = Find(tokens, next + 1, IsSetOperator))
        {
            last = next;
        }

        var end = StartOr(tokens, Find(tokens, last + 1, IsLock), sql.Length);
        var paging = Math.Min(StartOr(tokens, Find(tokens, last + 1, IsPaging), end), end);
        var orderBy = Math.Min(StartOr(tokens, Find(tokens, last + 1, IsOrderBy), paging), paging);
        var select = StartOr(tokens, first, orderBy);
        var (limit, rowsExamined) = SplitRowsExamined(sql[paging..end].Trim());
        return new QueryParts(
            sql[..select].Trim(), sql[select..orderBy].Trim(), sql[orderBy..paging].Trim(), limit, rowsExamined, sql[end..].Trim());
    }

    /// <summary>
    /// Reads <c>OFFSET n ROWS FETCH FIRST n ROWS ONLY|WITH TIES</c>, or one of its two parts, without comments. The
    /// offset or count is empty when its part isn't there; a FETCH with no count has 1.
    /// </summary>
    internal static bool TryReadOffsetFetch(string text, out string offset, out string count, out bool withTies)
    {
        var match = OffsetFetch.Match(text);
        offset = match.Groups["offset"].Value;
        count = match.Groups["fetch"].Success && !match.Groups["count"].Success ? "1" : match.Groups["count"].Value;
        withTies = match.Groups["ties"].Success;
        return match.Success;
    }

    /// <summary>Splits the RETURNING off the end of a statement; false when nothing follows the word. It's reserved in MariaDB.</summary>
    internal static bool TrySplitReturning(string sql, out string statement, out string returning)
    {
        var tokens = MySqlText.Tokenize(sql);
        var k = MySqlText.IndexOfWord(tokens, "RETURNING", 0);
        statement = k < 0 ? sql : sql[..tokens[k].Start].Trim();
        returning = k < 0 ? string.Empty : sql[tokens[k].End..].Trim();
        return k < 0 || returning.Length > 0;
    }

    /// <summary>Splits <c>table FOR PORTION OF period FROM a TO b</c> at its FOR; the portion is empty when there's none.</summary>
    internal static (string Table, string Portion) SplitPortion(string table)
    {
        var tokens = MySqlText.Tokenize(table);
        var k = Find(tokens, 0, (all, at) => IsAt(all, at, "FOR") && IsAt(all, at + 1, "PORTION") && IsAt(all, at + 2, "OF"));
        return k < 0 ? (table, string.Empty) : (table[..tokens[k].Start].Trim(), table[tokens[k + 2].End..].Trim());
    }

    /// <summary>Splits <c>SET STATEMENT settings FOR statement</c>.</summary>
    internal static bool TrySplitSetStatement(string sql, out string settings, out string statement)
    {
        settings = string.Empty;
        statement = string.Empty;
        var tokens = MySqlText.Tokenize(sql);
        var k = IsAt(tokens, 0, "SET") && IsAt(tokens, 1, "STATEMENT") ? MySqlText.IndexOfWord(tokens, "FOR", 2) : -1;
        if (k < 0)
        {
            return false;
        }

        settings = sql[tokens[1].End..tokens[k].Start].Trim();
        statement = sql[tokens[k].End..].Trim();
        return settings.Length > 0 && statement.Length > 0;
    }

    /// <summary>A block's text with <c>BEGIN NOT ATOMIC</c> as BEGIN, for MySQL's reader.</summary>
    internal static string WithoutNotAtomic(string sql, out bool isNotAtomic)
    {
        isNotAtomic = false;
        if (string.IsNullOrWhiteSpace(sql))
        {
            return sql;
        }

        var tokens = MySqlText.Tokenize(sql);
        var begin = tokens.Count > 0 && tokens[0].Kind == MySqlTokenKind.Label ? 1 : 0;
        isNotAtomic = IsAt(tokens, begin, "BEGIN") && IsAt(tokens, begin + 1, "NOT") && IsAt(tokens, begin + 2, "ATOMIC");
        return isNotAtomic ? sql[..tokens[begin].End] + sql[tokens[begin + 2].End..] : sql;
    }

    // LIMIT's text and the count of its ROWS EXAMINED. LIMIT ROWS EXAMINED n has no row count, so no LIMIT is left.
    private static (string Limit, string RowsExamined) SplitRowsExamined(string paging)
    {
        var tokens = MySqlText.Tokenize(paging);
        var k = MySqlText.IndexOfWord(tokens, "EXAMINED", 0);
        if (k < 2 || !IsAt(tokens, 0, Limit) || !IsAt(tokens, k - 1, "ROWS"))
        {
            return (paging, string.Empty);
        }

        var limit = paging[..tokens[k - 1].Start].Trim();
        return (limit.Length == Limit.Length ? string.Empty : limit, paging[tokens[k].End..].Trim());
    }

    // The first token at or after from, outside brackets, that matches, or -1.
    private static int Find(List<MySqlToken> tokens, int from, TokenMatch matches)
    {
        var depth = 0;
        for (var k = from; k < tokens.Count; k++)
        {
            if (depth == 0 && matches(tokens, k))
            {
                return k;
            }

            depth += MySqlText.DepthChange(tokens[k]);
        }

        return -1;
    }

    private static int StartOr(List<MySqlToken> tokens, int k, int otherwise) => k < 0 ? otherwise : tokens[k].Start;

    private static bool IsAt(List<MySqlToken> tokens, int k, string word) => k < tokens.Count && tokens[k].Is(word);

    private static bool IsSetOperator(List<MySqlToken> tokens, int k)
        => IsAt(tokens, k, "UNION") || IsAt(tokens, k, "INTERSECT") || IsAt(tokens, k, "EXCEPT");

    private static bool IsOrderBy(List<MySqlToken> tokens, int k)
        => IsAt(tokens, k, "ORDER") && IsAt(tokens, k + 1, "BY") && !MySqlText.IsInIndexHint(tokens, k);

    // FOR UPDATE, but not FOR SYSTEM_TIME or NEXT VALUE FOR; or LOCK IN SHARE MODE.
    private static bool IsLock(List<MySqlToken> tokens, int k)
        => (IsAt(tokens, k, "FOR") && IsAt(tokens, k + 1, "UPDATE")) || (IsAt(tokens, k, "LOCK") && IsAt(tokens, k + 1, "IN"));

    private static bool IsPaging(List<MySqlToken> tokens, int k)
        => IsAt(tokens, k, Limit) || IsAt(tokens, k, "FETCH") || IsOffsetRows(tokens, k);

    // A column can be named offset, so OFFSET is paging only with ROW or ROWS after its count. A number gives no
    // token, and a variable gives one.
    private static bool IsOffsetRows(List<MySqlToken> tokens, int k)
        => IsAt(tokens, k, "OFFSET") && (IsRows(tokens, k + 1) || (IsRows(tokens, k + 2) && !IsAt(tokens, k + 1, Limit)));

    private static bool IsRows(List<MySqlToken> tokens, int k) => IsAt(tokens, k, "ROWS") || IsAt(tokens, k, "ROW");
}
