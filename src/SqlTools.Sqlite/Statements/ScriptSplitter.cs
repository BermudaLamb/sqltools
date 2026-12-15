namespace SqlTools.Statements.Sqlite;

/// <summary>
/// Splits a SQLite script into its statements (#180): at each semicolon outside strings, comments and trigger
/// bodies. Only <c>CREATE TRIGGER</c>'s BEGIN opens a body; a BEGIN of its own starts a transaction, and its
/// semicolon ends it like any other statement's.
/// </summary>
internal static class ScriptSplitter
{
    // CREATE TEMP TRIGGER.
    private const int LeadingWordCount = 3;

    /// <summary>The statements of <paramref name="script"/>, trimmed, without the semicolons that end them.</summary>
    internal static List<string> Split(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var statements = new List<string>();
        var leadingWords = new List<string>();
        var start = 0;
        var open = 0;
        foreach (var token in SqliteText.Tokenize(script))
        {
            if (token.Kind == SqliteTokenKind.Semicolon && open == 0)
            {
                statements.Add(script[start..token.Start].Trim());
                start = token.End;
                leadingWords.Clear();
                continue;
            }

            if (token.Kind == SqliteTokenKind.Word && leadingWords.Count < LeadingWordCount) leadingWords.Add(token.Text);
            if (IsTrigger(leadingWords)) open = SqliteText.Nest(open, token);
        }

        statements.Add(script[start..].Trim());
        return statements.FindAll(SqliteText.HasCode);
    }

    private static bool IsTrigger(List<string> leadingWords)
        => leadingWords.Count > 1 && leadingWords[0] == "CREATE" && leadingWords.Contains("TRIGGER");
}
