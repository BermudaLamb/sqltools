namespace SqlTools.Statements.BigQuery;

/// <summary>
/// Splits a GoogleSQL script into its statements (#181): at each semicolon outside strings, comments and blocks, so
/// a <c>BEGIN ... END</c>, an IF, a loop or a <c>CREATE PROCEDURE</c> with its body is one statement.
/// </summary>
internal static class ScriptSplitter
{
    /// <summary>The statements of <paramref name="script"/>, trimmed, without the semicolons that end them.</summary>
    internal static List<string> Split(string script)
    {
        var statements = new List<string>();
        var nesting = new BlockNesting();
        var start = 0;
        var hasCode = false;
        foreach (var token in BigQueryText.Tokenize(script))
        {
            nesting.Read(token);
            if (token.Kind != BigQueryTokenKind.Semicolon || nesting.Depth > 0)
            {
                hasCode = true;
                continue;
            }

            if (hasCode) statements.Add(script[start..token.Start].Trim());
            start = token.End;
            hasCode = false;
        }

        if (hasCode) statements.Add(script[start..].Trim());
        return statements;
    }
}
