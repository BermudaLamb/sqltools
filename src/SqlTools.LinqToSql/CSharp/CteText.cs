namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// A CTE read from a parsed query's WITH text (#68): the parser keeps CTEs as text, so they're
/// split here into name, columns and query, and a recursive CTE into its anchor and the part that
/// reads back from it.
/// </summary>
internal sealed record CteText(string Name, IReadOnlyList<string>? Columns, string Body, string? Anchor, string? Recursive)
{
    internal static List<CteText> Split(string? text, Func<string, string>? mask = null)
    {
        var ctes = new List<CteText>();
        if (string.IsNullOrWhiteSpace(text)) return ctes;

        var tokens = Tokens(text, mask);
        var at = 0;
        if (at < tokens.Count && tokens[at].Is("WITH")) at++;
        if (at < tokens.Count && tokens[at].Is("RECURSIVE")) at++;
        while (at < tokens.Count && tokens[at].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName)
        {
            var name = tokens[at++].Value;
            var columns = ReadColumns(tokens, ref at);
            at = SkipToBody(tokens, at);
            if (at >= tokens.Count || !tokens[at].IsSymbol("(")) break;

            var end = SqlQueryModel.Close(tokens, at);
            var body = text[tokens[at].End..tokens[end].Start].Trim();
            var (anchor, recursive) = Recursion(name, body, mask);
            ctes.Add(new CteText(name, columns, body, anchor, recursive));
            at = end + 1;
            if (at < tokens.Count && tokens[at].IsSymbol(",")) at++;
        }

        return ctes;
    }

    // #178, #181: MySQL's and BigQuery's own strings and comments are blanked first, so a bracket or quote in one counts for nothing.
    private static List<SqlToken> Tokens(string text, Func<string, string>? mask) => SqlText.Tokens(mask is null ? text : mask(text));

    // A CTE's column list, name (a, b), if it has one; at moves past it.
    private static List<string>? ReadColumns(List<SqlToken> tokens, ref int at)
    {
        if (at >= tokens.Count || !tokens[at].IsSymbol("("))
        {
            return null;
        }

        var close = SqlQueryModel.Close(tokens, at);
        var columns = tokens.Skip(at + 1).Take(close - at - 1).Where(t => t.Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName)
            .Select(t => t.Value).ToList();
        at = close + 1;
        return columns;
    }

    // Past AS and Postgres's [NOT] MATERIALIZED, to where the CTE's bracketed query should start.
    private static int SkipToBody(List<SqlToken> tokens, int at)
    {
        if (at < tokens.Count && tokens[at].Is("AS")) at++;
        while (at < tokens.Count && (tokens[at].Is("NOT") || tokens[at].Is("MATERIALIZED"))) at++;
        return at;
    }

    // A UNION whose later part reads the CTE itself: the anchor before it, the recursive part after.
    private static (string? Anchor, string? Recursive) Recursion(string name, string body, Func<string, string>? mask)
    {
        var tokens = Tokens(body, mask);
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].IsSymbol("(")) depth++;
            else if (tokens[i].IsSymbol(")")) depth--;
            else if (depth == 0 && tokens[i].Is("UNION")) return SplitAtUnion(name, body, tokens, i);
        }

        return (null, null);
    }

    // The parts either side of the UNION at tokens[union], if the part after it reads the CTE itself.
    private static (string? Anchor, string? Recursive) SplitAtUnion(string name, string body, List<SqlToken> tokens, int union)
    {
        var after = union + 1 < tokens.Count && tokens[union + 1].Is("ALL") ? union + 2 : union + 1;
        var readsItself = tokens.Skip(after).Any(t => string.Equals(t.Value, name, StringComparison.OrdinalIgnoreCase)
            && t.Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName);
        if (!readsItself || after >= tokens.Count) return (null, null);
        return (body[..tokens[union].Start].Trim(), body[tokens[after].Start..].Trim());
    }
}
