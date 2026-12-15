using System.Globalization;
using SqlTools.Statements.Sqlite;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Rewrites SQLite text as the SQL <see cref="SqlText"/> reads (#180): <c>==</c> becomes <c>=</c>, a string after AS
/// becomes a name, and each <c>?</c> and <c>?1</c> becomes the parameter it's given. Names in any of SQLite's quotes,
/// named parameters, comments and the layout are kept.
/// </summary>
/// <param name="positional">Writes a <c>?</c> or <c>?1</c>, from the number SQLite gives it and how it's written.</param>
/// <param name="changed">Told what is rewritten, if anybody asks.</param>
internal sealed class SqliteSource(Func<int, string, string> positional, Action<string>? changed = null) : DialectSource(changed)
{
    // SQLite numbers every parameter: a name gets the next number where it first comes.
    private readonly Dictionary<int, string> _named = [];
    private int _highest;

    /// <summary>The numbers that named parameters have taken.</summary>
    internal IReadOnlyCollection<int> Named => _named.Keys;

    protected override int Skip(string sql, int i) => SqliteText.SkipQuotedOrComment(sql, i);

    protected override void Piece(string piece)
    {
        var quote = piece[0];
        if (quote is not ('\'' or '"' or '`') || piece.Length < 2 || piece[^1] != quote)
        {
            Written.Append(piece);
            return;
        }

        var value = piece[1..^1].Replace($"{quote}{quote}", quote.ToString(), StringComparison.Ordinal);
        if (quote == '\'' && FollowsAs())
        {
            TextAsName(value, note: true);
        }
        else if (quote != '\'' && value.Length < piece.Length - 2 && !value.Contains(']', StringComparison.Ordinal))
        {
            // A doubled quote in a name; in brackets it needs no doubling, which SqlText doesn't read.
            Written.Append('[').Append(value).Append(']');
        }
        else
        {
            Written.Append(piece);
        }
    }

    protected override int Character(string sql, int i)
    {
        var c = sql[i];
        if (c == '?') return Positional(sql, i);
        if (c is ':' or '@' or '$' && IsNameStart(sql, i)) return NamedParameter(sql, i);

        Written.Append(c);
        if (c != '=' || i + 1 >= sql.Length || sql[i + 1] != '=') return i + 1;

        Change("== → =");
        return i + 2;
    }

    // Whether the sign at i starts a parameter: a name comes after it, and it isn't the $ inside another name.
    private static bool IsNameStart(string sql, int i) =>
        i + 1 < sql.Length && (char.IsLetter(sql[i + 1]) || sql[i + 1] == '_') && (i == 0 || !IsWordPart(sql[i - 1]));

    private int NamedParameter(string sql, int i)
    {
        var end = i + 1;
        while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_')) end++;

        var name = sql[i..end];
        if (!_named.ContainsValue(name)) _named[++_highest] = name;
        Written.Append(name);
        return end;
    }

    // A bare ? is numbered one more than the highest before it. ?1 can be a named parameter's number: then it's that one.
    private int Positional(string sql, int i)
    {
        var end = i + 1;
        while (end < sql.Length && char.IsAsciiDigit(sql[end])) end++;

        var written = sql[i..end];
        var number = _highest + 1;
        if (end > i + 1 && !int.TryParse(sql.AsSpan(i + 1, end - i - 1), NumberStyles.None, CultureInfo.InvariantCulture, out number))
        {
            Written.Append(written);
            return end;
        }

        _highest = Math.Max(_highest, number);
        Written.Append(_named.TryGetValue(number, out var name) ? name : positional(number, written));
        return end;
    }
}
