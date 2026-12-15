using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Statements.BigQuery;

/// <summary>
/// A statement cut at its own keywords (#181), each clause running to the next keyword. Keywords in strings, names,
/// comments and brackets cut nothing.
/// </summary>
internal sealed class ClauseText
{
    /// <summary>The name of the clause that holds the other queries of a UNION, INTERSECT or EXCEPT, each after its operator.</summary>
    internal const string SetOperation = "UNION";

    private static readonly string[] SelectKeywords =
    [
        "SELECT", "FROM", "WHERE", "GROUP", "HAVING", "QUALIFY", "WINDOW", SetOperation, "ORDER", "LIMIT", "OFFSET",
    ];

    private readonly string _sql;
    private readonly List<Cut> _cuts = [];

    private ClauseText(string sql)
    {
        _sql = sql;
    }

    // Where a clause's keyword starts, and where its text does.
    private readonly record struct Cut(string Keyword, int Start, int TextStart);

    /// <summary>Cuts a SELECT, without its WITH, into its clauses; null when it can't be.</summary>
    internal static ClauseText? OfSelect(string sql) => Of(sql, SelectKeywords);

    /// <summary>
    /// Cuts <paramref name="sql"/> at <paramref name="keywords"/>. Null when it doesn't start with the first one, has
    /// one twice or out of their order, or uses pipe syntax: cut there, it would be misread.
    /// </summary>
    internal static ClauseText? Of(string sql, params string[] keywords)
    {
        var tokens = BigQueryText.Tokenize(sql);
        if (tokens.Count == 0 || !tokens[0].Is(keywords[0]) || tokens.Exists(IsPipe)) return null;

        var text = new ClauseText(sql);
        var last = -1;
        for (var k = 0; k < tokens.Count; k++)
        {
            var order = OrderAt(tokens, k, keywords);
            if (order < 0 || IsPassedOver(keywords, last, order)) continue;
            if (order <= last) return null;

            text._cuts.Add(CutAt(tokens, k, keywords[order]));
            last = order;
        }

        return text;
    }

    /// <summary>The clause's text with its comments, trimmed; empty when there's no such clause.</summary>
    internal string Raw(string keyword)
    {
        var at = IndexOf(keyword);
        return at < 0 ? string.Empty : _sql[_cuts[at].TextStart..End(at)].Trim();
    }

    /// <summary>
    /// Puts the clause's text in <paramref name="clause"/>, and its comments in the clause's comment. The first
    /// clause gets the comments before the statement too. Nothing changes when there's no such clause.
    /// </summary>
    internal void Fill(ISqlClause clause, string keyword)
    {
        var at = IndexOf(keyword);
        if (at < 0) return;

        clause.Clause = BigQueryText.WithoutComments(Raw(keyword), out _);
        BigQueryText.WithoutComments(_sql[(at == 0 ? 0 : _cuts[at].Start)..End(at)], out var comment);
        clause.Comment = comment;
    }

    private int IndexOf(string keyword) => _cuts.FindIndex(cut => cut.Keyword == keyword);

    private int End(int at) => at + 1 < _cuts.Count ? _cuts[at + 1].Start : _sql.Length;

    // The other queries' clauses belong to the set operation, and only LIMIT has an OFFSET: it's a name anywhere else.
    private static bool IsPassedOver(string[] keywords, int last, int order)
        => (last >= 0 && keywords[last] == SetOperation && order <= last)
            || (keywords[order] == "OFFSET" && (last < 0 || keywords[last] != "LIMIT"));

    private static Cut CutAt(List<BigQueryToken> tokens, int k, string keyword)
    {
        if (keyword != SetOperation)
        {
            // GROUP and ORDER come with a BY.
            return new Cut(keyword, tokens[k].Start, tokens[keyword is "GROUP" or "ORDER" ? k + 1 : k].End);
        }

        // The operator is part of the clause's text, with the INNER, FULL or LEFT OUTER before it.
        while (tokens[k - 1].IsAny("INNER", "FULL", "LEFT", "OUTER")) k--;
        return new Cut(keyword, tokens[k].Start, tokens[k].Start);
    }

    // Which of the keywords the token is, or -1.
    private static int OrderAt(List<BigQueryToken> tokens, int k, string[] keywords)
    {
        var token = tokens[k];
        var next = k + 1 < tokens.Count ? tokens[k + 1] : default;
        if (token.Depth > 0 || token.Kind != BigQueryTokenKind.Word) return -1;

        return token.Text switch
        {
            // SELECT * EXCEPT (a) has no DISTINCT.
            SetOperation or "INTERSECT" or "EXCEPT" => next.IsAny("ALL", "DISTINCT") ? Array.IndexOf(keywords, SetOperation) : -1,
            "GROUP" or "ORDER" when !next.Is("BY") => -1,

            // a IS DISTINCT FROM b.
            "FROM" when k > 0 && tokens[k - 1].Is("DISTINCT") => -1,
            var word => Array.IndexOf(keywords, word),
        };
    }

    private static bool IsPipe(BigQueryToken token) => token is { Kind: BigQueryTokenKind.Pipe, Depth: 0 };
}
