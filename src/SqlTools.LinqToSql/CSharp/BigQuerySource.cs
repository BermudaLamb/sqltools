using System.Globalization;
using System.Text;
using SqlTools.Statements.BigQuery;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// Rewrites GoogleSQL text as the SQL <see cref="SqlText"/> reads (#181), so nothing after it needs to know BigQuery's
/// own: strings in either quote, in three quotes or raw become plain <c>'text'</c> with their escapes read, <c>#</c>
/// comments become <c>--</c>, <c>`project.dataset.table`</c> becomes a name in backticks for each part, a dashed name
/// such as <c>my-project</c> goes in backticks, and each <c>?</c> becomes the parameter it's given.
/// Bytes such as <c>b'…'</c>, other comments and the layout are kept.
/// </summary>
/// <param name="placeholder">Writes the next <c>?</c>.</param>
/// <param name="changed">Told what is rewritten, if anybody asks.</param>
/// <param name="escapes">True when the SQL is for a dialect that reads backslash escapes too.</param>
internal sealed class BigQuerySource(Func<string> placeholder, Action<string>? changed = null, bool escapes = false)
    : DialectSource(changed)
{
    private string? _sql;
    private Dictionary<int, int> _pieces = [];

    /// <summary>True when the text has bytes, such as <c>b'…'</c>, which are kept as written.</summary>
    internal bool HasBytes { get; private set; }

    /// <summary>
    /// The GoogleSQL text with its strings and comments blanked, at the same length, so a place in it is the same
    /// place in <paramref name="sql"/>. Names in backticks are kept.
    /// </summary>
    internal static string Mask(string sql)
    {
        var text = new StringBuilder(sql);
        foreach (var token in BigQueryText.TokenizeAll(sql).Where(token => IsText(sql, token)))
        {
            text.Remove(token.Start, token.End - token.Start).Insert(token.Start, new string(' ', token.End - token.Start));
        }

        return text.ToString();
    }

    private static bool IsText(string sql, BigQueryToken token) =>
        token.Kind == BigQueryTokenKind.Comment || (token.Kind == BigQueryTokenKind.Quoted && sql[token.Start] != '`');

    protected override int Skip(string sql, int i)
    {
        if (!ReferenceEquals(sql, _sql))
        {
            _sql = sql;
            _pieces = BigQueryText.TokenizeAll(sql).Where(token => IsPiece(sql, token)).ToDictionary(token => token.Start, token => token.End);
        }

        return _pieces.TryGetValue(i, out var end) ? end : i;
    }

    // A string, a name in backticks, a comment, or a name with a dash in it.
    private static bool IsPiece(string sql, BigQueryToken token) => token.Kind switch
    {
        BigQueryTokenKind.Comment or BigQueryTokenKind.Quoted => true,
        BigQueryTokenKind.Name => sql.AsSpan(token.Start, token.End - token.Start).Contains('-'),
        _ => false,
    };

    protected override void Piece(string piece)
    {
        // A string starts with its quote, or with r or b before it; a dashed name has none.
        var quote = piece.IndexOfAny(['\'', '"']);
        switch (piece[0])
        {
            case '`':
                Name(piece);
                break;
            case '#':
                Written.Append("--").Append(piece, 1, piece.Length - 1);
                Change("# comments → -- comments");
                break;
            case var c when quote >= 0 && (quote == 0 || char.IsLetter(c)):
                Text(piece, quote);
                break;
            case var c when char.IsLetterOrDigit(c) || c == '_':
                Written.Append('`').Append(piece).Append('`');
                Change("names with a dash → `names`");
                break;
            default:
                Written.Append(piece);
                break;
        }
    }

    protected override int Character(string sql, int i)
    {
        if (sql[i] == '?')
        {
            Written.Append(placeholder());
        }
        else
        {
            Written.Append(sql[i]);
        }

        return i + 1;
    }

    // `project.dataset.table` is one name in BigQuery; the others need each part in quotes of its own.
    private void Name(string piece)
    {
        var inner = piece.Length > 1 && piece[^1] == '`' ? piece[1..^1] : null;
        if (inner is null || !inner.Contains('.', StringComparison.Ordinal) || inner.Contains('\\', StringComparison.Ordinal))
        {
            Written.Append(piece);
            return;
        }

        Written.AppendJoin('.', inner.Split('.').Select(part => $"`{part}`"));
        Change("`project.dataset.table` → `project`.`dataset`.`table`");
    }

    // A string, after its prefix: r for raw, b for bytes. Bytes, and a string that isn't closed, are kept as written.
    private void Text(string piece, int prefixLength)
    {
        var prefix = piece[..prefixLength];
        var quote = piece[prefixLength];
        var width = piece.AsSpan(prefixLength).StartsWith(new string(quote, 3)) && piece.Length - prefixLength >= 6 ? 3 : 1;
        var closed = piece.Length - prefixLength >= 2 * width && piece.EndsWith(new string(quote, width), StringComparison.Ordinal);
        if (prefix.Contains('b', StringComparison.OrdinalIgnoreCase) || !closed)
        {
            HasBytes |= closed;
            Written.Append(piece);
            return;
        }

        var raw = prefix.Length > 0;
        var inner = piece[(prefixLength + width)..^width];
        var value = raw ? inner : Value(inner);
        var text = escapes ? value.Replace("\\", "\\\\", StringComparison.Ordinal) : value;
        Written.Append('\'').Append(text.Replace("'", "''", StringComparison.Ordinal)).Append('\'');
        Notes(quote, width, raw, value != inner);
    }

    private void Notes(char quote, int width, bool raw, bool escaped)
    {
        if (raw) Change("r'text' → 'text'");
        if (width == 3) Change($"{new string(quote, 3)}text{new string(quote, 3)} → 'text'");
        else if (quote == '"') Change("\"text\" → 'text'");
        if (escaped) Change("\\ escapes in text → the characters they stand for");
    }

    // What a GoogleSQL string holds: each backslash escape is the character it stands for.
    private static string Value(string inner)
    {
        var value = new StringBuilder();
        var i = 0;
        while (i < inner.Length)
        {
            if (inner[i] == '\\' && i + 1 < inner.Length)
            {
                i = Escape(inner, i + 1, value);
            }
            else
            {
                value.Append(inner[i++]);
            }
        }

        return value.ToString();
    }

    // The character the escape at inner[i], after its backslash, stands for. Returns where reading goes on.
    private static int Escape(string inner, int i, StringBuilder value)
    {
        var c = inner[i];
        var (start, digits, style) = c switch
        {
            'x' or 'X' => (i + 1, 2, NumberStyles.AllowHexSpecifier),
            'u' => (i + 1, 4, NumberStyles.AllowHexSpecifier),
            'U' => (i + 1, 8, NumberStyles.AllowHexSpecifier),
            >= '0' and <= '7' => (i, 3, NumberStyles.None),
            _ => (i, 0, NumberStyles.None),
        };
        if (digits > 0 && start + digits <= inner.Length && Code(inner.Substring(start, digits), style) is { } code)
        {
            value.Append(char.ConvertFromUtf32(code));
            return start + digits;
        }

        value.Append(c switch
        {
            'a' => '\a',
            'b' => '\b',
            'f' => '\f',
            'n' => '\n',
            'r' => '\r',
            't' => '\t',
            'v' => '\v',
            _ => c,
        });
        return i + 1;
    }

    // A character's code from its hex or octal digits, or null when they aren't one.
    private static int? Code(string digits, NumberStyles style)
    {
        int code;
        if (style == NumberStyles.AllowHexSpecifier)
        {
            if (!int.TryParse(digits, style, CultureInfo.InvariantCulture, out code)) return null;
        }
        else
        {
            if (!digits.All(d => d is >= '0' and <= '7')) return null;
            code = digits.Aggregate(0, (total, d) => (total * 8) + (d - '0'));
        }

        return code is >= 0 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF) ? code : null;
    }
}
