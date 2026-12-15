namespace SqlTools.Statements.BigQuery;

/// <summary>
/// The parts of an <c>INSERT [INTO] table [(columns)] VALUES (row), ... | query</c> (#181), each with its comments.
/// The rows are without their brackets; there are none when <c>Source</c> is a query.
/// </summary>
internal sealed record InsertText(string Lead, string Table, string Columns, string AfterTable, string Source, List<string> Rows)
{
    /// <summary>Splits an INSERT; null for a statement that can't be split.</summary>
    internal static InsertText? Split(string sql)
    {
        var tokens = BigQueryText.Tokenize(sql);
        if (tokens.Count < 2 || !tokens[0].Is("INSERT")) return null;

        var table = tokens[1].Is("INTO") ? 2 : 1;
        var tableEnd = tokens.FindIndex(token => token.Kind == BigQueryTokenKind.Open || IsSource(token));
        if (tableEnd <= table) return null;

        var source = tableEnd;
        var columns = string.Empty;
        if (tokens[tableEnd].Kind == BigQueryTokenKind.Open && !IsQueryInBrackets(tokens, tableEnd))
        {
            var close = BigQueryText.ClosingIndex(tokens, tableEnd);
            if (close < 0 || close + 1 == tokens.Count) return null;
            columns = sql[tokens[tableEnd].End..tokens[close].Start];
            source = close + 1;
        }

        var rows = new List<string>();
        var isRead = tokens[source].Is("VALUES")
            ? TryReadRows(sql, tokens, source + 1, rows)
            : IsSource(tokens[source]) || IsQueryInBrackets(tokens, source);
        if (!isRead) return null;

        return new InsertText(
            sql[..tokens[table].Start],
            sql[tokens[table].Start..tokens[tableEnd].Start],
            columns,
            sql[tokens[tableEnd].Start..tokens[source].Start],
            sql[tokens[source].Start..].Trim(),
            rows);
    }

    private static bool IsSource(BigQueryToken token) => token.IsAny("VALUES", "SELECT", "WITH");

    // (SELECT ...), or (SELECT ...) UNION ALL (SELECT ...).
    private static bool IsQueryInBrackets(List<BigQueryToken> tokens, int at)
    {
        var inside = tokens.FindIndex(at, token => token.Kind != BigQueryTokenKind.Open);
        return inside > at && tokens[inside].IsAny("SELECT", "WITH");
    }

    // (1, 2), (3, 4) and nothing else.
    private static bool TryReadRows(string sql, List<BigQueryToken> tokens, int at, List<string> rows)
    {
        while (at < tokens.Count && tokens[at].Kind == BigQueryTokenKind.Open)
        {
            var close = BigQueryText.ClosingIndex(tokens, at);
            if (close < 0) return false;

            rows.Add(sql[tokens[at].End..tokens[close].Start]);
            if (close + 1 == tokens.Count) return true;
            if (tokens[close + 1].Kind != BigQueryTokenKind.Comma) return false;
            at = close + 2;
        }

        return false;
    }
}
