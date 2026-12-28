using SqlTools.SqlBreakdown.Lexing;

namespace SqlTools.Statements.SapAse;

/// <summary>
/// What SQL Server has and SAP ASE 15.5, 15.7 and 16.0 don't (#183), so a statement that uses it is refused with a
/// note saying what to use instead, and what ASE has that's newer than 15.5, so a note can name the version.
/// </summary>
internal static class AseFeatures
{
    /// <summary>Why a query with a CTE is refused.</summary>
    internal const string CteNote =
        "SAP ASE has no common table expressions (WITH ... AS): use a derived table or a #temp table instead.";

    /// <summary>The note on a query with the old outer joins, which ASE still runs.</summary>
    internal const string OuterJoinNote =
        "The WHERE clause has Transact-SQL outer joins (*= or =*), kept as written: SAP ASE still runs them, but can't mix them with ANSI joins in one query.";

    /// <summary>The note on a query paged with ROWS LIMIT.</summary>
    internal const string RowsLimitNote = "ROWS LIMIT needs SAP ASE 16.0 SP03 or later: earlier versions have only SELECT TOP n.";

    private const string Paging = "use SELECT TOP n, or ROWS LIMIT n OFFSET m, which SAP ASE has from 16.0 SP03";

    // SQL Server's functions, with what to use instead; empty for nothing ASE has.
    private static readonly Dictionary<string, string> Functions = new(StringComparer.Ordinal)
    {
        ["TRY_CONVERT"] = "use CONVERT",
        ["TRY_CAST"] = "use CONVERT or CAST",
        ["TRY_PARSE"] = "use CONVERT",
        ["PARSE"] = "use CONVERT",
        ["IIF"] = "use CASE",
        ["CHOOSE"] = "use CASE",
        ["CONCAT_WS"] = "join the strings with +",
        ["STRING_AGG"] = string.Empty,
        ["STRING_SPLIT"] = string.Empty,
        ["FORMAT"] = "use CONVERT with a style, or STR",
        ["EOMONTH"] = "use DATEADD",
        ["DATEFROMPARTS"] = "use CONVERT",
        ["SYSDATETIME"] = "use GETDATE",
        ["JSON_VALUE"] = string.Empty,
        ["OPENJSON"] = string.Empty,
    };

    /// <summary>
    /// Why SAP ASE can't run <paramref name="statement"/>, a query, an INSERT, UPDATE or DELETE, or an EXEC; null
    /// when it can, as far as these checks go, and for any other statement, such as a block, whose own statements are
    /// checked as they are read.
    /// </summary>
    internal static string? Unsupported(string statement)
    {
        var tokens = AseText.Tokenize(statement);
        if (tokens.Count == 0 || !tokens[0].IsAny("WITH", "SELECT", "INSERT", "UPDATE", "DELETE", "EXEC", "EXECUTE")) return null;
        if (tokens[0].Is("WITH"))
        {
            return CteNote;
        }

        for (var k = 0; k < tokens.Count; k++)
        {
            if (UnsupportedAt(tokens, k) is { } note) return note;
        }

        return MixedJoins(tokens) ?? MoreRows(tokens);
    }

    private static string? UnsupportedAt(List<RegexToken> tokens, int k)
    {
        var token = tokens[k];
        var next = At(tokens, k + 1);
        if (token.Kind != RegexTokenKind.Word) return null;
        if (next.Kind == RegexTokenKind.Open && Functions.TryGetValue(token.Text, out var instead))
        {
            var use = instead.Length == 0 ? string.Empty : $": {instead} instead";
            return $"SAP ASE has no {token.Text} function, which is SQL Server's{use}.";
        }

        return token.Text switch
        {
            "OFFSET" when !IsRowsLimitOffset(tokens, k) => $"SAP ASE has no OFFSET ... FETCH: {Paging}.",
            "FETCH" when next.IsAny("FIRST", "NEXT") => $"SAP ASE has no OFFSET ... FETCH: {Paging}.",
            "LIMIT" when !At(tokens, k - 1).Is("ROWS") => $"SAP ASE has no LIMIT clause: {Paging}.",
            "APPLY" when At(tokens, k - 1).IsAny("CROSS", "OUTER") =>
                "SAP ASE has no CROSS APPLY or OUTER APPLY, which are SQL Server's: use a join or a derived table instead.",
            "FULL" when next.IsAny("JOIN", "OUTER") =>
                "SAP ASE has no FULL OUTER JOIN: use a LEFT JOIN and a RIGHT JOIN joined by UNION instead.",
            "CROSS" when next.Is("JOIN") => "SAP ASE has no CROSS JOIN: list the tables with commas instead.",
            "INTERSECT" or "EXCEPT" => $"SAP ASE has no {token.Text}: use EXISTS or NOT EXISTS instead.",
            "OVER" when next.Kind == RegexTokenKind.Open =>
                "SAP ASE has no window functions (OVER): use a GROUP BY, a subquery or a #temp table instead.",
            "OUTPUT" when token.Depth == 0 && tokens[0].IsAny("INSERT", "UPDATE", "DELETE") =>
                "SAP ASE has no OUTPUT clause, which is SQL Server's: query the rows before or after the statement instead.",
            "OPTION" when token.Depth == 0 && next.Kind == RegexTokenKind.Open =>
                "SAP ASE has no OPTION (...) query hints, which are SQL Server's: ASE has an abstract plan, PLAN '...', instead.",
            "WITH" when next.Kind == RegexTokenKind.Open || next.Is("TIES") => WithNote(next),
            "TOP" when next.Kind == RegexTokenKind.Open || At(tokens, k + 2).Is("PERCENT") =>
                "SAP ASE's TOP takes a number of rows: it has no TOP (expression), PERCENT or WITH TIES.",
            _ => null,
        };
    }

    private static string WithNote(RegexToken next)
        => next.Is("TIES")
            ? "SAP ASE's TOP takes a number of rows: it has no TOP (expression), PERCENT or WITH TIES."
            : "SAP ASE has no WITH (...) table hints, which are SQL Server's: ASE has HOLDLOCK, NOHOLDLOCK, READPAST and (INDEX ...) after the table instead.";

    // ROWS LIMIT n OFFSET m: the OFFSET of ASE 16.0 SP03's paging.
    private static bool IsRowsLimitOffset(List<RegexToken> tokens, int k)
        => k >= 3 && At(tokens, k - 3).Is("ROWS") && At(tokens, k - 2).Is("LIMIT");

    // ASE error 11041: its outer joins and ANSI joins can't both be in one query.
    private static string? MixedJoins(List<RegexToken> tokens)
    {
        var top = tokens.FindAll(token => token.Depth == 0);
        var isOldOuter = top.Exists(token => token.Text is "*=" or "=*");
        return isOldOuter && top.Exists(token => token.Is("JOIN"))
            ? "SAP ASE can't mix Transact-SQL outer joins (*= and =*) with ANSI joins in one query (error 11041): use one or the other."
            : null;
    }

    // INSERT ... VALUES (1), (2): ASE's VALUES has one row.
    private static string? MoreRows(List<RegexToken> tokens)
    {
        if (!tokens[0].Is("INSERT")) return null;

        var values = tokens.FindIndex(token => token.Depth == 0 && token.Is("VALUES"));
        if (values < 0 || At(tokens, values + 1).Kind != RegexTokenKind.Open) return null;

        var close = AseText.ClosingIndex(tokens, values + 1);
        return close > 0 && At(tokens, close + 1).Kind == RegexTokenKind.Comma
            ? "SAP ASE's INSERT takes one row of VALUES: insert each row on its own, or use INSERT ... SELECT ... UNION ALL SELECT ... instead."
            : null;
    }

    private static RegexToken At(List<RegexToken> tokens, int k) => k >= 0 && k < tokens.Count ? tokens[k] : default;
}
