namespace SqlTools.Statements.Redshift;

/// <summary>
/// Splits a Redshift script into its statements (#182): at each semicolon outside strings, comments, <c>$$</c> bodies
/// and PL/pgSQL blocks, so a <c>CREATE PROCEDURE ... AS $$ ... $$</c> or a <c>BEGIN ... END</c> is one statement.
/// </summary>
internal static class ScriptSplitter
{
    /// <summary>The statements of <paramref name="script"/>, trimmed, without the semicolons that end them.</summary>
    internal static List<string> Split(string script)
    {
        var statements = new List<string>();
        var nesting = new BlockNesting();
        var tokens = RedshiftText.Tokenize(script);
        var start = 0;
        var hasCode = false;
        for (var k = 0; k < tokens.Count; k++)
        {
            nesting.Read(tokens, k);
            if (tokens[k].Kind != RedshiftTokenKind.Semicolon || nesting.Depth > 0)
            {
                hasCode = true;
                continue;
            }

            if (hasCode) statements.Add(script[start..tokens[k].Start].Trim());
            start = tokens[k].End;
            hasCode = false;
        }

        if (hasCode) statements.Add(script[start..].Trim());
        return statements;
    }
}
