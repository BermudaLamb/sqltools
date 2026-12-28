using SqlTools.Breakdowns.SqlAnywhere;
using SqlTools.SqlBreakdown.Lexing;

namespace SqlTools.Statements.SqlAnywhere;

/// <summary>
/// What SQL Anywhere 12, 16 and 17 don't have, or what this package doesn't read (#184), so a statement that has it
/// is refused with a note saying what to use instead; and the notes on what's kept as written.
/// </summary>
internal static class SaFeatures
{
    /// <summary>The note on a query paged with LIMIT.</summary>
    internal const string LimitNote =
        "LIMIT is a keyword only when the database's reserved_keywords option has it, which SQL Anywhere 12 doesn't by default: TOP n START AT m runs without it.";

    /// <summary>Why a statement with a // comment is refused.</summary>
    internal const string SlashCommentNote =
        "Comments that start with // aren't read by this package: write them with -- or /* */ instead.";

    private const string Paging = "use TOP n START AT m, or LIMIT n OFFSET m";

    // Other dialects' functions, with what SQL Anywhere has instead.
    private static readonly Dictionary<string, (string Owner, string Instead)> Functions = new(StringComparer.Ordinal)
    {
        ["TRY_CONVERT"] = ("SQL Server's", "use CAST or CONVERT"),
        ["IIF"] = ("SQL Server's", "use IF ... THEN ... ELSE ... ENDIF, or CASE"),
        ["STRING_AGG"] = ("SQL Server's and PostgreSQL's", "use LIST"),
        ["GROUP_CONCAT"] = ("MySQL's", "use LIST"),
    };

    /// <summary>
    /// Why SQL Anywhere can't run <paramref name="statement"/>, a query, an INSERT, UPDATE or DELETE, a CALL or an
    /// EXEC, written in <paramref name="syntax"/>; null when it can, as far as these checks go, and for any other
    /// statement, such as a block, whose own statements are checked as they are read.
    /// </summary>
    internal static string? Unsupported(string statement, SqlAnywhereSyntax syntax)
    {
        var tokens = SaText.Tokenize(statement);
        if (tokens.Count == 0) return null;
        if (syntax == SqlAnywhereSyntax.Watcom && tokens[0].IsAny("EXEC", "EXECUTE") && !SaText.At(tokens, 1).Is("IMMEDIATE"))
        {
            return "EXEC is Transact-SQL: in Watcom SQL call a procedure with CALL, or read the statement as SqlAnywhereSyntax.TransactSql.";
        }

        if (!tokens[0].IsAny("WITH", "SELECT", "INSERT", "UPDATE", "DELETE", "CALL", "EXEC", "EXECUTE")) return null;

        for (var k = 0; k < tokens.Count; k++)
        {
            if (UnsupportedAt(tokens, k) is { } note) return note;
        }

        return MoreRows(tokens);
    }

    private static string? UnsupportedAt(List<RegexToken> tokens, int k)
    {
        var token = tokens[k];
        var next = SaText.At(tokens, k + 1);
        if (token.Kind == RegexTokenKind.Other && token.Text is "*=" or "=*")
        {
            return "SQL Anywhere 12 and later don't run Transact-SQL outer joins (*= and =*): use LEFT OUTER JOIN or RIGHT OUTER JOIN instead.";
        }

        if (token.Kind != RegexTokenKind.Word) return null;
        if (next.Kind == RegexTokenKind.Open && Functions.TryGetValue(token.Text, out var instead))
        {
            return $"SQL Anywhere has no {token.Text} function, which is {instead.Owner}: {instead.Instead} instead.";
        }

        return token.Text switch
        {
            "OFFSET" when !IsLimitOffset(tokens, k) => $"SQL Anywhere has no OFFSET ... FETCH: {Paging}.",
            "FETCH" when next.IsAny("FIRST", "NEXT") && token.Depth == 0 && !tokens[0].Is("FETCH") => $"SQL Anywhere has no OFFSET ... FETCH: {Paging}.",
            "OUTPUT" when token.Depth == 0 && tokens[0].IsAny("INSERT", "UPDATE", "DELETE") =>
                "SQL Anywhere has no OUTPUT clause, which is SQL Server's: query the rows before or after the statement instead.",
            "TOP" when next.Kind == RegexTokenKind.Open =>
                "TOP (expression) isn't read by this package: write TOP n with a number or a variable, and START AT m for an offset.",
            "TOP" when SaText.At(tokens, k + 2).Is("PERCENT") || (next.IsCount && SaText.At(tokens, k + 2).Is("WITH") && SaText.At(tokens, k + 3).Is("TIES")) =>
                "SQL Anywhere's TOP takes a number of rows: it has no TOP n PERCENT or WITH TIES.",
            _ => null,
        };
    }

    // LIMIT n OFFSET m.
    private static bool IsLimitOffset(List<RegexToken> tokens, int k)
        => k >= 2 && SaText.At(tokens, k - 2).Is("LIMIT") && SaText.At(tokens, k - 1).IsCount;

    // INSERT ... VALUES (1), (2): this package reads one row of VALUES.
    private static string? MoreRows(List<RegexToken> tokens)
    {
        if (!tokens[0].Is("INSERT")) return null;

        var values = tokens.FindIndex(token => token.Depth == 0 && token.Is("VALUES"));
        if (values < 0 || SaText.At(tokens, values + 1).Kind != RegexTokenKind.Open) return null;

        var close = SaText.ClosingIndex(tokens, values + 1);
        return close > 0 && SaText.At(tokens, close + 1).Kind == RegexTokenKind.Comma
            ? "This package reads one row of VALUES in an INSERT: insert each row on its own, or use INSERT ... SELECT ... UNION ALL SELECT ... instead."
            : null;
    }
}
