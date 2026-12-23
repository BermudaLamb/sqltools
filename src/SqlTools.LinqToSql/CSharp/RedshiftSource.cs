using System.Text;
using SqlTools.Statements.Redshift;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Rewrites Redshift's text as the SQL <see cref="SqlText"/> reads (#182), so nothing after it needs to know Redshift's
/// own: a string's backslash escapes, as in <c>'it\'s'</c>, become what they stand for, with <c>''</c> for a quote.
/// A string with a word just before it, such as <c>E'…'</c>, names, <c>$$ … $$</c> bodies, comments and the layout
/// are kept.
/// </summary>
/// <param name="changed">Told what is rewritten, if anybody asks.</param>
/// <param name="escapes">True when the SQL is for a dialect that reads backslash escapes too: only <c>\'</c> is rewritten.</param>
internal sealed class RedshiftSource(Action<string>? changed = null, bool escapes = false) : DialectSource(changed)
{
    private string? _sql;
    private Dictionary<int, int> _pieces = [];

    /// <summary>
    /// The Redshift text with its strings and comments blanked, at the same length, so a place in it is the same place
    /// in <paramref name="sql"/>. Names in double quotes are kept.
    /// </summary>
    internal static string Mask(string sql)
    {
        var text = new StringBuilder(sql);
        foreach (var token in RedshiftText.TokenizeAll(sql).Where(token => IsText(sql, token)))
        {
            text.Remove(token.Start, token.End - token.Start).Insert(token.Start, new string(' ', token.End - token.Start));
        }

        return text.ToString();
    }

    private static bool IsText(string sql, RedshiftToken token) =>
        token.Kind == RedshiftTokenKind.Comment || (token.Kind == RedshiftTokenKind.Quoted && sql[token.Start] != '"');

    protected override int Skip(string sql, int i)
    {
        if (!ReferenceEquals(sql, _sql))
        {
            _sql = sql;
            _pieces = RedshiftText.TokenizeAll(sql)
                .Where(token => token.Kind is RedshiftTokenKind.Comment or RedshiftTokenKind.Quoted)
                .ToDictionary(token => token.Start, token => token.End);
        }

        return _pieces.TryGetValue(i, out var end) ? end : i;
    }

    protected override void Piece(string piece)
    {
        // A name, a $$ body, a comment, a string with no escape in it, or one with a word before it, as E'…', is kept.
        var prefixed = Written.Length > 0 && IsWordPart(Written[^1]);
        if (piece[0] != '\'' || prefixed || !piece.Contains('\\', StringComparison.Ordinal))
        {
            Written.Append(piece);
            return;
        }

        if (escapes)
        {
            Written.Append(QuotesDoubled(piece));
            return;
        }

        if (RedshiftText.StringValue(piece) is not { } value)
        {
            Written.Append(piece);
            return;
        }

        Written.Append('\'').Append(value.Replace("'", "''", StringComparison.Ordinal)).Append('\'');
        Change("\\ escapes in text → the characters they stand for, as Redshift reads them");
    }

    protected override int Character(string sql, int i)
    {
        Written.Append(sql[i]);
        return i + 1;
    }

    // The string with each \' as '', and every other escape as it is, for a dialect that reads them the same way.
    private string QuotesDoubled(string piece)
    {
        var text = new StringBuilder(piece.Length);
        var i = 0;
        while (i < piece.Length)
        {
            if (piece[i] == '\\' && i + 1 < piece.Length)
            {
                var quote = piece[i + 1] == '\'';
                text.Append(quote ? "''" : piece.Substring(i, 2));
                if (quote) Change("\\' in text → ''");
                i += 2;
            }
            else
            {
                text.Append(piece[i++]);
            }
        }

        return text.ToString();
    }
}
