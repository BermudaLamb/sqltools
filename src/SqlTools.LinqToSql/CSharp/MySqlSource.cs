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
/// <param name="mariaDb">True when the text is MariaDB's (#179).</param>
internal sealed class MySqlSource(Func<string> placeholder, Action<string>? changed = null, bool escapes = false, bool mariaDb = false)
    : DialectSource(changed)
{
    /// <summary>
    /// True when the text has a <c>/*! … */</c> comment, which MySQL runs and the others skip, or MariaDB's
    /// <c>/*M! … */</c>.
    /// </summary>
    internal bool HasVersionComment { get; private set; }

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

    protected override int Skip(string sql, int i) => MySqlText.Skip(sql, i);

    // A whole string, backtick name or comment.
    protected override void Piece(string piece)
    {
        switch (piece[0])
        {
            case '\'' or '"':
                Text(piece);
                break;
            case '`' when piece.Contains("``", StringComparison.Ordinal):
                // A backtick in a name; in brackets it needs no doubling, which SqlText doesn't read.
                Written.Append('[').Append(piece[1..^1].Replace("``", "`", StringComparison.Ordinal)).Append(']');
                break;
            case '#':
                Written.Append("--").Append(piece, 1, piece.Length - 1);
                Change("# comments → -- comments");
                break;
            default:
                HasVersionComment |= piece.StartsWith("/*!", StringComparison.Ordinal) || (mariaDb && piece.StartsWith("/*M!", StringComparison.Ordinal));
                Written.Append(piece);
                break;
        }
    }

    // A string. After AS it's a column's name, which only MySQL and SQL Server take in quotes of this kind.
    private void Text(string piece)
    {
        var value = Value(piece);
        if (FollowsAs())
        {
            TextAsName(value, note: piece[0] == '\'');
            return;
        }

        var inner = escapes ? value.Replace("\\", "\\\\", StringComparison.Ordinal) : value;
        var text = $"'{inner.Replace("'", "''", StringComparison.Ordinal)}'";
        Written.Append(text);
        if (piece[0] == '"')
        {
            Change("\"text\" → 'text'");
        }
        else if (text != piece)
        {
            Change("\\ escapes in text → the characters they stand for");
        }
    }

    // One character outside strings, names and comments, or the two of an operator; returns where reading goes on.
    protected override int Character(string sql, int i)
    {
        var c = sql[i];
        if (c == '?')
        {
            Written.Append(placeholder());
            return i + 1;
        }

        if (c is '|' or '&' && i + 1 < sql.Length && sql[i + 1] == c)
        {
            Operator(sql, i, c == '|' ? "OR" : "AND");
            return i + 2;
        }

        // a--1 takes -1 from a in MySQL; the others would read a comment.
        if (c == '-' && Written.Length > 0 && Written[^1] == '-') Written.Append(' ');
        Written.Append(c);
        return i + 1;
    }

    // MySQL's || and && as the words they mean, with a space either side.
    private void Operator(string sql, int i, string word)
    {
        if (Written.Length > 0 && !char.IsWhiteSpace(Written[^1])) Written.Append(' ');
        Written.Append(word);
        if (i + 2 < sql.Length && !char.IsWhiteSpace(sql[i + 2])) Written.Append(' ');
        Change($"{sql.Substring(i, 2)} → {word}, as {(mariaDb ? "MariaDB" : "MySQL")} reads it by default");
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
