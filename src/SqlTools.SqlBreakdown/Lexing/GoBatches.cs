namespace SqlTools.SqlBreakdown.Lexing;

/// <summary>
/// A script cut into batches at its <c>go</c> lines (#183, #184, #328), as SAP ASE's and SQL Anywhere's Transact-SQL
/// scripts are. A <c>go</c> ends a batch when it is alone on its line, or has only a count after it. One in a string,
/// a name or a comment ends nothing, as the dialect's <see cref="RegexLexer"/> reads it as part of that.
/// </summary>
internal static class GoBatches
{
    /// <summary>Where each batch starts and ends: a <c>go</c> line ends one, and the next starts after that line.</summary>
    /// <param name="lexer">The dialect's lexer.</param>
    /// <param name="script">The script.</param>
    /// <returns>Each batch's start and end in the script, in order; the whole script when it has no <c>go</c>.</returns>
    internal static List<(int Start, int End)> Of(RegexLexer lexer, string script)
    {
        var batches = new List<(int, int)>();
        var start = 0;
        var tokens = lexer.TokenizeAll(script);
        var k = 0;
        while (k < tokens.Count)
        {
            if (!IsGo(script, tokens, k, out var lineEnd))
            {
                k++;
                continue;
            }

            batches.Add((start, tokens[k].Start));
            start = lineEnd;
            while (k < tokens.Count && tokens[k].Start < lineEnd) k++;
        }

        batches.Add((start, script.Length));
        return batches;
    }

    // A go alone on its line, or with a count after it. Where its line ends is where the next batch starts.
    private static bool IsGo(string script, List<RegexToken> tokens, int k, out int lineEnd)
    {
        lineEnd = 0;
        if (!tokens[k].Is("GO")) return false;

        var lineStart = script.LastIndexOf('\n', Math.Max(tokens[k].Start - 1, 0)) + 1;
        if (tokens[k].Start > 0 && !string.IsNullOrWhiteSpace(script[lineStart..tokens[k].Start])) return false;

        var lineBreak = script.IndexOf('\n', tokens[k].End);
        lineEnd = lineBreak < 0 ? script.Length : lineBreak + 1;
        var rest = script[tokens[k].End..lineEnd].Trim();
        return rest.Length == 0 || rest.All(char.IsDigit);
    }
}
