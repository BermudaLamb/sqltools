using System.Text;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Rewrites one dialect's text as the SQL <see cref="SqlText"/> reads (#178, #180), so nothing after it needs to
/// know that dialect's own. The dialect says where its strings, names and comments end, and how to write each.
/// </summary>
/// <param name="changed">Told what is rewritten, if anybody asks.</param>
internal abstract class DialectSource(Action<string>? changed)
{
    /// <summary>The SQL written so far.</summary>
    protected StringBuilder Written { get; } = new();

    /// <summary>The dialect's text as plain SQL.</summary>
    internal string Read(string sql)
    {
        Written.Clear();
        var i = 0;
        while (i < sql.Length)
        {
            var end = Skip(sql, i);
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

        return Written.ToString();
    }

    /// <summary>After the string, quoted name or comment that starts at <paramref name="i"/>, or <paramref name="i"/> when none does.</summary>
    protected abstract int Skip(string sql, int i);

    /// <summary>Writes a whole string, quoted name or comment.</summary>
    protected abstract void Piece(string piece);

    /// <summary>Writes what starts at <paramref name="i"/> outside those; returns where reading goes on.</summary>
    protected abstract int Character(string sql, int i);

    protected void Change(string note) => changed?.Invoke(note);

    /// <summary>Writes a string that's a column's name, because it comes after AS, in quotes for a name.</summary>
    protected void TextAsName(string value, bool note)
    {
        Written.Append(value.Contains('"', StringComparison.Ordinal) ? $"[{value}]" : $"\"{value}\"");
        if (note) Change("AS 'name' → AS \"name\"");
    }

    /// <summary>Whether the last word written is AS.</summary>
    protected bool FollowsAs()
    {
        var at = Written.Length - 1;
        while (at >= 0 && char.IsWhiteSpace(Written[at])) at--;
        return at >= 1 && Written[at] is 's' or 'S' && Written[at - 1] is 'a' or 'A'
            && (at == 1 || !IsWordPart(Written[at - 2]));
    }

    protected static bool IsWordPart(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';
}
