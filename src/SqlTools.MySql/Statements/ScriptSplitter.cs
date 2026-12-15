using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.Statements.MySql;

/// <summary>
/// Splits a MySQL script into its statements (#178), as the mysql client does: at each delimiter outside strings,
/// names and comments. The delimiter is <c>;</c> until a <c>DELIMITER //</c> line changes it. A <c>;</c> inside a
/// compound statement (<c>BEGIN ... END</c>, as in a stored program's body) doesn't end it, so a procedure can be
/// written without changing the delimiter; another delimiter ends a statement wherever it is, as in the client.
/// </summary>
internal sealed class ScriptSplitter
{
    private const string DefaultDelimiter = ";";

    // DELIMITER and the new delimiter, at the start of a line; the rest of the line goes with it.
    private static readonly Regex DelimiterCommand = new(
        @"\GDELIMITER[ \t]+(?<delimiter>\S+)[^\r\n]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexDefaults.MatchTimeout);

    private readonly string _script;
    private readonly bool _mariaDb;
    private readonly List<string> _statements = [];
    private readonly List<MySqlToken> _read = [];
    private readonly BlockNesting _nesting = new();
    private string _delimiter = DefaultDelimiter;
    private int _start;

    private ScriptSplitter(string script, bool mariaDb)
    {
        _script = script;
        _mariaDb = mariaDb;
    }

    /// <summary>The statements of <paramref name="script"/>, trimmed, without their delimiters and DELIMITER lines.</summary>
    /// <param name="script">The script.</param>
    /// <param name="mariaDb">Whether a <c>/*M! ... */</c> comment is code, so one on its own is a statement (#179).</param>
    internal static List<string> Split(string script, bool mariaDb = false)
    {
        ArgumentNullException.ThrowIfNull(script);
        var splitter = new ScriptSplitter(script, mariaDb);
        var i = 0;
        while (i < script.Length)
        {
            i = splitter.Step(i);
        }

        splitter.Cut(script.Length, script.Length);
        return splitter._statements;
    }

    /// <summary>Whether <paramref name="sql"/> holds a semicolon of its own, so a script needs another delimiter for it.</summary>
    internal static bool NeedsDelimiter(string sql)
        => MySqlText.Tokenize(sql).Exists(token => token.Kind == MySqlTokenKind.Semicolon);

    // Reads what is at i; where reading goes on.
    private int Step(int i)
    {
        if (TryChangeDelimiter(i, out var next))
        {
            return next;
        }

        var skipped = MySqlText.Skip(_script, i);
        if (skipped > i)
        {
            return skipped;
        }

        if (string.CompareOrdinal(_script, i, _delimiter, 0, _delimiter.Length) == 0)
        {
            return ReadDelimiter(i);
        }

        _read.Clear();
        var end = MySqlText.ReadToken(_script, i, _read);
        _read.ForEach(_nesting.Read);
        return end;
    }

    // A ; ends the statement outside compound statements; another delimiter ends it anywhere.
    private int ReadDelimiter(int i)
    {
        var next = i + _delimiter.Length;
        if (!string.Equals(_delimiter, DefaultDelimiter, StringComparison.Ordinal))
        {
            Cut(i, next);
            return next;
        }

        _nesting.Read(new MySqlToken(MySqlTokenKind.Semicolon, DefaultDelimiter, i, next));
        if (_nesting.Depth == 0)
        {
            Cut(i, next);
        }

        return next;
    }

    // A DELIMITER line before the statement's text changes the delimiter.
    private bool TryChangeDelimiter(int i, out int next)
    {
        next = i;
        if (_script[i] is not ('D' or 'd') || !IsLineStart(i) || MySqlText.HasCode(_script[_start..i], _mariaDb))
        {
            return false;
        }

        var command = DelimiterCommand.Match(_script, i);
        if (!command.Success)
        {
            return false;
        }

        _delimiter = command.Groups["delimiter"].Value;
        next = command.Index + command.Length;
        _start = next;
        _nesting.Reset();
        return true;
    }

    private bool IsLineStart(int i)
    {
        var lineStart = i == 0 ? 0 : _script.LastIndexOf('\n', i - 1) + 1;
        return string.IsNullOrWhiteSpace(_script[lineStart..i]);
    }

    // Ends the statement before end; the next starts at next.
    private void Cut(int end, int next)
    {
        var statement = _script[_start..end].Trim();
        if (MySqlText.HasCode(statement, _mariaDb))
        {
            _statements.Add(statement);
        }

        _start = next;
        _nesting.Reset();
    }
}
