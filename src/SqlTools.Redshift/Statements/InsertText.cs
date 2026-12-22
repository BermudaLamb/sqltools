namespace SqlTools.Statements.Redshift;

/// <summary>
/// The parts of an <c>INSERT INTO table [(columns)] VALUES (row), ... | DEFAULT VALUES | query</c> (#182), each with
/// its comments. The rows are without their brackets; there are none when <c>Source</c> is a query or DEFAULT VALUES.
/// </summary>
internal sealed record InsertText(string Lead, string Table, string Columns, string AfterTable, string Source, List<string> Rows)
{
    /// <summary>Whether the row is made of the columns' defaults.</summary>
    internal bool IsDefaultValues { get; private init; }

    /// <summary>Splits an INSERT; null for a statement that can't be split.</summary>
    internal static InsertText? Split(string sql)
    {
        var tokens = RedshiftText.Tokenize(sql);
        if (tokens.Count < 3 || !tokens[0].Is("INSERT")) return null;

        var table = tokens[1].Is("INTO") ? 2 : 1;
        var tableEnd = tokens.FindIndex(table, token => token.Kind == RedshiftTokenKind.Open || IsSource(token));
        if (tableEnd <= table) return null;

        var source = tableEnd;
        var columns = string.Empty;
        if (tokens[tableEnd].Kind == RedshiftTokenKind.Open && !IsQueryInBrackets(tokens, tableEnd))
        {
            var close = RedshiftText.ClosingIndex(tokens, tableEnd);
            if (close < 0 || close + 1 == tokens.Count) return null;
            columns = sql[tokens[tableEnd].End..tokens[close].Start];
            source = close + 1;
        }

        var rows = new List<string>();
        var isDefault = tokens[source].Is("DEFAULT");
        var isRead = isDefault
            ? source + 2 == tokens.Count && tokens[source + 1].Is("VALUES")
            : IsRead(sql, tokens, source, rows);
        if (!isRead) return null;

        return new InsertText(
            sql[..tokens[table].Start],
            sql[tokens[table].Start..tokens[tableEnd - 1].End],
            columns,
            sql[tokens[tableEnd - 1].End..tokens[source].Start],
            sql[tokens[source].Start..].Trim(),
            rows)
        { IsDefaultValues = isDefault };
    }

    private static bool IsSource(RedshiftToken token) => token.IsAny("VALUES", "SELECT", "WITH", "DEFAULT");

    // Rows of VALUES, or a query.
    private static bool IsRead(string sql, List<RedshiftToken> tokens, int source, List<string> rows)
        => tokens[source].Is("VALUES")
            ? TryReadRows(sql, tokens, source + 1, rows)
            : IsSource(tokens[source]) || IsQueryInBrackets(tokens, source);

    // (SELECT ...), or (SELECT ...) UNION ALL (SELECT ...).
    private static bool IsQueryInBrackets(List<RedshiftToken> tokens, int at)
    {
        var inside = tokens.FindIndex(at, token => token.Kind != RedshiftTokenKind.Open);
        return inside > at && tokens[inside].IsAny("SELECT", "WITH");
    }

    // (1, 2), (3, 4) and nothing else.
    private static bool TryReadRows(string sql, List<RedshiftToken> tokens, int at, List<string> rows)
    {
        while (at < tokens.Count && tokens[at].Kind == RedshiftTokenKind.Open)
        {
            var close = RedshiftText.ClosingIndex(tokens, at);
            if (close < 0) return false;

            rows.Add(sql[tokens[at].End..tokens[close].Start]);
            if (close + 1 == tokens.Count) return true;
            if (tokens[close + 1].Kind != RedshiftTokenKind.Comma) return false;
            at = close + 2;
        }

        return false;
    }
}
