using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Statements.Redshift;

/// <summary>
/// A statement cut at its own keywords (#182), each clause running to the next keyword. Keywords in strings, names,
/// comments and brackets cut nothing.
/// </summary>
internal sealed class ClauseText
{
    private readonly string _sql;
    private readonly List<Cut> _cuts = [];

    private ClauseText(string sql)
    {
        _sql = sql;
    }

    // Where a clause's keyword starts, and where its text does.
    private readonly record struct Cut(string Keyword, int Start, int TextStart);

    /// <summary>
    /// Cuts <paramref name="sql"/> at <paramref name="keywords"/>. Null when it doesn't start with the first one, or
    /// has one twice or out of their order: cut there, it would be misread.
    /// </summary>
    internal static ClauseText? Of(string sql, params string[] keywords)
    {
        var tokens = RedshiftText.Tokenize(sql);
        if (tokens.Count == 0 || !tokens[0].Is(keywords[0])) return null;

        var text = new ClauseText(sql);
        var last = -1;
        for (var k = 0; k < tokens.Count; k++)
        {
            var order = OrderAt(tokens, k, keywords);
            if (order < 0) continue;
            if (order <= last) return null;

            text._cuts.Add(new Cut(keywords[order], tokens[k].Start, tokens[k].End));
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

        clause.Clause = RedshiftText.WithoutComments(Raw(keyword), out _);
        RedshiftText.WithoutComments(_sql[(at == 0 ? 0 : _cuts[at].Start)..End(at)], out var comment);
        clause.Comment = comment;
    }

    private int IndexOf(string keyword) => _cuts.FindIndex(cut => cut.Keyword == keyword);

    private int End(int at) => at + 1 < _cuts.Count ? _cuts[at + 1].Start : _sql.Length;

    // Which of the keywords the token is, or -1. One in brackets is another statement's, and a IS DISTINCT FROM b has no FROM.
    private static int OrderAt(List<RedshiftToken> tokens, int k, string[] keywords)
    {
        var token = tokens[k];
        if (token.Depth > 0 || token.Kind != RedshiftTokenKind.Word) return -1;
        if (token.Is("FROM") && k > 0 && tokens[k - 1].Is("DISTINCT")) return -1;

        return Array.IndexOf(keywords, token.Text);
    }
}
