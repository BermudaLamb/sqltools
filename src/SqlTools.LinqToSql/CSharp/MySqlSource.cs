using System.Text;
using MySqlText = SqlTools.Statements.MySql.MySqlText;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Rewrites MySQL text as the SQL <see cref="SqlText"/> reads (#178), so nothing after it needs to know MySQL's own:
/// <c>"text"</c> and backslash escapes become plain <c>'text'</c>, <c>#</c> comments become <c>--</c>, <c>||</c>
/// and <c>&amp;&amp;</c> become OR and AND, and each <c>?</c> becomes the parameter it's given.
/// Backtick names, other comments and the layout are kept.
/// </summary>
/// <param name="placeholder">Writes the next <c>?</c>.</param>
/// <param name="changed">Told what is rewritten, if anybody asks.</param>
/// <param name="escapes">True when the SQL is for a dialect that reads backslash escapes too.</param>
internal sealed class MySqlSource(Func<string> placeholder, Action<string>? changed = null, bool escapes = false)
{
    private readonly StringBuilder _text = new();

    /// <summary>True when the text has a <c>/*! … */</c> comment, which MySQL runs and the others skip.</summary>
    internal bool HasVersionComment { get; private set; }

    /// <summary>The MySQL text as plain SQL.</summary>
    internal string Read(string sql)
    {
        _text.Clear();
        var i = 0;
        while (i < sql.Length)
        {
            var end = MySqlText.Skip(sql, i);
            if (end > i)
            {
                Piece(sql[i..end]);
                i = end;
            }
            else
            {
                i = Character(sql, i);
            }
        }

        return _text.ToString();
    }

    /// <summary>
    /// The MySQL text with its strings and comments blanked, at the same length, so a place in it is the same
    /// place in <paramref name="sql"/>.
    /// </summary>
    internal static string Mask(string sql)
    {
        var text = new StringBuilder(sql.Length);
        var i = 0;
        while (i < sql.Length)
        {
            var end = MySqlText.Skip(sql, i);
            if (end > i && sql[i] != '`')
            {
                text.Append(' ', end - i);
            }
            else
            {
                end = Math.Max(end, i + 1);
                text.Append(sql, i, end - i);
            }

            i = end;
        }

        return text.ToString();
    }

    // A whole string, backtick name or comment.
    private void Piece(string piece)
    {
        switch (piece[0])
        {
            case '\'' or '"':
                Text(piece);
                break;
            case '`' when piece.Contains("``", StringComparison.Ordinal):
                // A backtick in a name; in brackets it needs no doubling, which SqlText doesn't read.
                _text.Append('[').Append(piece[1..^1].Replace("``", "`", StringComparison.Ordinal)).Append(']');
                break;
            case '#':
                _text.Append("--").Append(piece, 1, piece.Length - 1);
                changed?.Invoke("# comments → -- comments");
                break;
            default:
                HasVersionComment |= piece.StartsWith("/*!", StringComparison.Ordinal);
                _text.Append(piece);
                break;
        }
    }

    // A string. After AS it's a column's name, which only MySQL and SQL Server take in quotes of this kind.
    private void Text(string piece)
    {
        var value = Value(piece);
        if (FollowsAs())
        {
            var name = value.Contains('"', StringComparison.Ordinal) ? $"[{value}]" : $"\"{value}\"";
            _text.Append(name);
            if (piece[0] == '\'') changed?.Invoke("AS 'name' → AS \"name\"");
            return;
        }

        var inner = escapes ? value.Replace("\\", "\\\\", StringComparison.Ordinal) : value;
        var text = $"'{inner.Replace("'", "''", StringComparison.Ordinal)}'";
        _text.Append(text);
        if (piece[0] == '"')
        {
            changed?.Invoke("\"text\" → 'text'");
        }
        else if (text != piece)
        {
            changed?.Invoke("\\ escapes in text → the characters they stand for");
        }
    }

    // Whether the last word written is AS.
    private bool FollowsAs()
    {
        var at = _text.Length - 1;
        while (at >= 0 && char.IsWhiteSpace(_text[at])) at--;
        return at >= 1 && _text[at] is 's' or 'S' && _text[at - 1] is 'a' or 'A'
            && (at == 1 || !MySqlText.IsWordPart(_text[at - 2]));
    }

    // One character outside strings, names and comments, or the two of an operator; returns where reading goes on.
    private int Character(string sql, int i)
    {
        var c = sql[i];
        if (c == '?')
        {
            _text.Append(placeholder());
            return i + 1;
        }

        if (c is '|' or '&' && i + 1 < sql.Length && sql[i + 1] == c)
        {
            Operator(sql, i, c == '|' ? "OR" : "AND");
            return i + 2;
        }

        // a--1 takes -1 from a in MySQL; the others would read a comment.
        if (c == '-' && _text.Length > 0 && _text[^1] == '-') _text.Append(' ');
        _text.Append(c);
        return i + 1;
    }

    // MySQL's || and && as the words they mean, with a space either side.
    private void Operator(string sql, int i, string word)
    {
        if (_text.Length > 0 && !char.IsWhiteSpace(_text[^1])) _text.Append(' ');
        _text.Append(word);
        if (i + 2 < sql.Length && !char.IsWhiteSpace(sql[i + 2])) _text.Append(' ');
        changed?.Invoke($"{sql.Substring(i, 2)} → {word}, as MySQL reads it by default");
    }

    // What a MySQL string holds: a doubled quote is one, and a backslash escape is the character it stands for.
    private static string Value(string literal)
    {
        var quote = literal[0];
        var value = new StringBuilder();
        var i = 1;
        while (i < literal.Length)
        {
            var c = literal[i++];
            if (c == '\\' && i < literal.Length)
            {
                value.Append(Escaped(literal[i++]));
            }
            else if (c != quote)
            {
                value.Append(c);
            }
            else if (i < literal.Length)
            {
                value.Append(quote);
                i++;
            }
        }

        return value.ToString();
    }

    // \% and \_ keep their backslash, for LIKE.
    private static string Escaped(char c) => c switch
    {
        '0' => "\0",
        'b' => "\b",
        'n' => "\n",
        'r' => "\r",
        't' => "\t",
        'Z' => "\u001A",
        '%' or '_' => $"\\{c}",
        _ => c.ToString(),
    };
}
