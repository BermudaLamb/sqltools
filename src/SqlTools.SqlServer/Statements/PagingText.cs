using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.SqlServer;

/// <summary>
/// Splits the row paging off the end of ORDER BY's text (#190, #191): <c>OFFSET n [ROW|ROWS]</c>,
/// <c>FETCH FIRST|NEXT n ROW|ROWS ONLY</c> and <c>LIMIT n</c>, in any order. Only the row counts are kept.
/// </summary>
internal static class PagingText
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;

    private static readonly Regex Offset = new(@"^OFFSET\s+(?<n>.+?)(?:\s+ROWS?)?$", Options, RegexDefaults.MatchTimeout);
    private static readonly Regex Fetch = new(@"^FETCH\s+(?:FIRST|NEXT)(?:\s+(?<n>.+?))?\s+ROWS?\s+ONLY$", Options, RegexDefaults.MatchTimeout);
    private static readonly Regex Limit = new(@"^LIMIT\s+(?<n>.+)$", Options, RegexDefaults.MatchTimeout);
    private static readonly string[] Keywords = ["OFFSET", "FETCH", "LIMIT"];

    /// <summary>
    /// Splits <paramref name="text"/> into its ordering and its paging. False, with the text left whole, when there's
    /// no paging or it isn't one of the forms above, such as a column named <c>offset</c>.
    /// </summary>
    /// <param name="text">ORDER BY's text.</param>
    /// <param name="mayHaveNoOrder">Whether paging can stand without ordering, as LIMIT can in PostgreSQL.</param>
    /// <param name="orderBy">The ordering, without the paging.</param>
    /// <param name="offset">OFFSET's row count, or null.</param>
    /// <param name="fetch">FETCH's or LIMIT's row count, or null. <c>LIMIT ALL</c> and <c>LIMIT NULL</c> have none.</param>
    internal static bool TrySplit(string text, bool mayHaveNoOrder, out string orderBy, out string? offset, out string? fetch)
    {
        orderBy = text;
        offset = null;
        fetch = null;
        var starts = KeywordStarts(text);
        if (starts.Count == 0)
        {
            return false;
        }

        var order = text[..starts[0]].Trim();
        if (order.Length == 0 ? !mayHaveNoOrder : order.EndsWith(','))
        {
            return false;
        }

        string? skip = null;
        string? take = null;
        for (var k = 0; k < starts.Count; k++)
        {
            var part = text[starts[k]..(k + 1 < starts.Count ? starts[k + 1] : text.Length)].Trim();
            if (!ReadPart(part, ref skip, ref take))
            {
                return false;
            }
        }

        orderBy = order;
        offset = skip;
        fetch = take;
        return true;
    }

    // One OFFSET, FETCH or LIMIT part into skip or take; false when it isn't one, or repeats one.
    private static bool ReadPart(string part, ref string? skip, ref string? take)
    {
        if (Offset.Match(part) is { Success: true } offset && skip is null)
        {
            skip = Count(offset);
            return skip is not null;
        }

        if (Fetch.Match(part) is { Success: true } fetch && take is null)
        {
            take = fetch.Groups["n"].Success ? Count(fetch) : "1";
            return take is not null;
        }

        if (Limit.Match(part) is { Success: true } limit && take is null)
        {
            var count = Count(limit);
            take = string.Equals(count, "ALL", StringComparison.OrdinalIgnoreCase) || string.Equals(count, "NULL", StringComparison.OrdinalIgnoreCase)
                ? null
                : count;
            return count is not null;
        }

        return false;
    }

    // The row count, or null when it's ASC or DESC: then the word was a column, as in ORDER BY offset DESC.
    private static string? Count(Match match)
    {
        var count = match.Groups["n"].Value.Trim();
        return count.Equals("ASC", StringComparison.OrdinalIgnoreCase) || count.Equals("DESC", StringComparison.OrdinalIgnoreCase)
            ? null
            : count;
    }

    // Where each OFFSET, FETCH or LIMIT word starts, outside brackets, strings and quoted names. A parameter
    // can have the same name, as in LIMIT :limit (#211).
    private static List<int> KeywordStarts(string text)
    {
        var starts = new List<int>();
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (SqlTextSpans.EndOfPrefixedString(text, i) is var end && end > i)
            {
                i = end - 1;
            }
            else if (c is '\'' or '"' or '[')
            {
                i = Close(text, i, c == '[' ? ']' : c);
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
            }
            else if (depth == 0 && (i == 0 || !(IsWordPart(text[i - 1]) || text[i - 1] == ':')) && KeywordAt(text, i))
            {
                starts.Add(i);
            }
        }

        return starts;
    }

    private static int Close(string text, int open, char close)
    {
        var end = text.IndexOf(close, open + 1);
        return end < 0 ? text.Length : end;
    }

    private static bool KeywordAt(string text, int i) =>
        Keywords.Any(word => string.Compare(text, i, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0
                             && (i + word.Length == text.Length || !IsWordPart(text[i + word.Length])));

    private static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '@' or '#' or '$' or '.';
}
