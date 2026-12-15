namespace SqlTools.Statements.Oracle;

/// <summary>
/// Splits an Oracle script into its statements (#170): at each semicolon outside strings, comments and
/// BEGIN ... END blocks, and at each line holding only <c>/</c>, as SQL*Plus does. A stored PL/SQL unit
/// (<c>CREATE PROCEDURE</c>, <c>FUNCTION</c>, <c>PACKAGE</c>, <c>TRIGGER</c>, <c>TYPE</c>) ends only at a
/// <c>/</c> line or the end of the script, since the semicolons in it end its own statements.
/// </summary>
internal sealed class ScriptSplitter
{
    private const int LeadingWordCount = 6;

    private static readonly HashSet<string> CreateWords = new(StringComparer.Ordinal)
    {
        "CREATE", "OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE", "EDITIONING"
    };

    private static readonly HashSet<string> UnitKinds = new(StringComparer.Ordinal)
    {
        "PROCEDURE", "FUNCTION", "PACKAGE", "TRIGGER", "TYPE", "LIBRARY"
    };

    private readonly string _script;
    private readonly List<string> _statements = [];
    private readonly List<string> _leadingWords = [];
    private readonly BlockNesting _nesting = new();
    private int _start;

    private ScriptSplitter(string script)
    {
        _script = script;
    }

    /// <summary>The statements of <paramref name="script"/>, trimmed, without their ending <c>;</c> or <c>/</c>.</summary>
    internal static List<string> Split(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var splitter = new ScriptSplitter(script);
        foreach (var token in PlSqlText.Tokenize(script))
        {
            splitter.Read(token);
        }

        splitter.Cut(script.Length, script.Length);
        return splitter._statements;
    }

    /// <summary>Whether <paramref name="sql"/> creates a stored PL/SQL unit, which a <c>/</c> line ends.</summary>
    internal static bool IsPlSqlUnit(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return IsPlSqlUnit(PlSqlText.Tokenize(sql)
            .Where(token => token.Kind == PlSqlTokenKind.Word)
            .Select(token => token.Text)
            .Take(LeadingWordCount)
            .ToList());
    }

    private static bool IsPlSqlUnit(List<string> leadingWords)
        => leadingWords.Count > 0
           && leadingWords[0] == "CREATE"
           && leadingWords.SkipWhile(CreateWords.Contains).FirstOrDefault() is { } kind
           && UnitKinds.Contains(kind);

    private void Read(PlSqlToken token)
    {
        if (token.Kind == PlSqlTokenKind.Slash
            || (token.Kind == PlSqlTokenKind.Semicolon && _nesting.Depth == 0 && !IsPlSqlUnit(_leadingWords)))
        {
            Cut(token.Start, token.End);
            return;
        }

        if (token.Kind == PlSqlTokenKind.Word && _leadingWords.Count < LeadingWordCount)
        {
            _leadingWords.Add(token.Text);
        }

        _nesting.Read(token);
    }

    // Ends the statement before end; the next starts at next.
    private void Cut(int end, int next)
    {
        var statement = _script[_start..end].Trim();
        if (PlSqlText.HasCode(statement))
        {
            _statements.Add(statement);
        }

        _start = next;
        _leadingWords.Clear();
        _nesting.Reset();
    }
}
