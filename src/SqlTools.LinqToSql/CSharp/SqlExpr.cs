using System.Text;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// A small reader of SQL clause text (#68): enough of SQL's expressions to write them as C#.
/// It doesn't validate SQL; what it can't read becomes a <see cref="SqlExpr.Raw"/> the writer
/// marks "Not in LINQ".
/// </summary>
internal abstract record SqlExpr
{
    /// <summary>The SQL this was read from, with its spacing tidied, for comments and comparisons.</summary>
    public string Text { get; init; } = string.Empty;

    internal sealed record Column(string? Qualifier, string Name) : SqlExpr;

    internal sealed record Star(string? Qualifier) : SqlExpr;

    internal sealed record Number(string Value) : SqlExpr;

    internal sealed record Str(string Value) : SqlExpr;

    internal sealed record Bool(bool Value) : SqlExpr;

    internal sealed record Null : SqlExpr;

    internal sealed record Parameter(string Name) : SqlExpr;

    internal sealed record Binary(string Op, SqlExpr Left, SqlExpr Right) : SqlExpr;

    internal sealed record Not(SqlExpr Operand) : SqlExpr;

    internal sealed record Negate(SqlExpr Operand) : SqlExpr;

    internal sealed record IsNull(SqlExpr Operand, bool Negated) : SqlExpr;

    internal sealed record Like(SqlExpr Operand, SqlExpr Pattern, bool Negated) : SqlExpr;

    internal sealed record In(SqlExpr Operand, IReadOnlyList<SqlExpr> Items, bool Negated) : SqlExpr;

    internal sealed record Between(SqlExpr Operand, SqlExpr Low, SqlExpr High, bool Negated) : SqlExpr;

    internal sealed record Call(string Name, IReadOnlyList<SqlExpr> Arguments, bool Distinct, bool StarArgument, bool Windowed) : SqlExpr;

    internal sealed record Case(SqlExpr? Subject, IReadOnlyList<(SqlExpr When, SqlExpr Then)> Whens, SqlExpr? Else) : SqlExpr;

    internal sealed record Cast(SqlExpr Operand, string Type) : SqlExpr;

    internal sealed record Parens(SqlExpr Inner) : SqlExpr;

    /// <summary>SQL this reader doesn't take apart, such as a subquery, with why.</summary>
    internal sealed record Raw(string Why) : SqlExpr;
}

/// <summary>A token of SQL, with where it starts and ends in the text.</summary>
internal readonly record struct SqlToken(SqlTokenKind Kind, string Value, int Start, int End)
{
    public bool Is(string word) => Kind == SqlTokenKind.Word && string.Equals(Value, word, StringComparison.OrdinalIgnoreCase);

    public bool IsSymbol(string symbol) => Kind == SqlTokenKind.Symbol && Value == symbol;
}

internal enum SqlTokenKind
{
    Word,
    QuotedName,
    Number,
    String,
    Parameter,
    Symbol,
}

internal static class SqlText
{
    /// <summary>Splits SQL into tokens. Comments are dropped, and where each starts goes to <paramref name="comments"/> when it's given.</summary>
    internal static List<SqlToken> Tokens(string sql, List<int>? comments = null)
    {
        var tokens = new List<SqlToken>();
        var i = 0;
        while (i < sql.Length)
        {
            var start = i;
            if (char.IsWhiteSpace(sql[i]))
            {
                i++;
            }
            else if (SkipComment(sql, ref i))
            {
                comments?.Add(start);
            }
            else
            {
                tokens.Add(ReadToken(sql, ref i));
            }
        }

        return tokens;
    }

    // Moves past a -- or /* comment starting at i; false when none does.
    private static bool SkipComment(string sql, ref int i)
    {
        if (sql[i] == '-' && At(sql, i + 1) == '-')
        {
            var lineBreak = sql.IndexOf('\n', i);
            i = lineBreak < 0 ? sql.Length : lineBreak;
            return true;
        }

        if (sql[i] == '/' && At(sql, i + 1) == '*')
        {
            var close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
            i = close < 0 ? sql.Length : close + 2;
            return true;
        }

        return false;
    }

    // The token starting at i, moving i past it.
    private static SqlToken ReadToken(string sql, ref int i)
    {
        var start = i;
        var c = sql[i];
        var next = At(sql, i + 1);
        if (StartsString(c, next))
        {
            return ReadString(sql, ref i);
        }

        if (StartsQuotedName(c))
        {
            return ReadQuotedName(sql, ref i);
        }

        if (StartsParameter(c, next))
        {
            i++;
            return Run(sql, ref i, start, SqlTokenKind.Parameter, IsNamePart);
        }

        if (StartsNumber(c, next))
        {
            return Run(sql, ref i, start, SqlTokenKind.Number, IsNumberPart);
        }

        if (StartsWord(c))
        {
            return Run(sql, ref i, start, SqlTokenKind.Word, IsWordPart);
        }

        return ReadSymbol(sql, ref i);
    }

    // A string, or N before one.
    private static bool StartsString(char c, char next) => c == '\'' || (c is 'N' or 'n' && next == '\'');

    private static bool StartsQuotedName(char c) => c is '[' or '"' or '`';

    // @name, :name or $1; :: is a cast, which IsNamePart already refuses.
    private static bool StartsParameter(char c, char next) => c is '@' or ':' or '$' && IsNamePart(next);

    private static bool StartsNumber(char c, char next) => char.IsDigit(c) || (c == '.' && char.IsDigit(next));

    private static bool StartsWord(char c) => char.IsLetter(c) || c is '_' or '#';

    private static bool IsNumberPart(char c) => char.IsDigit(c) || c == '.';

    private static bool IsWordPart(char c) => IsNamePart(c) || c is '$' or '#';

    // A two-character symbol such as <> or ::, else one character.
    private static SqlToken ReadSymbol(string sql, ref int i)
    {
        var start = i;
        var two = i + 1 < sql.Length ? sql.Substring(i, 2) : string.Empty;
        var symbol = two is "<>" or "!=" or "<=" or ">=" or "||" or "::" ? two : sql[i].ToString();
        i += symbol.Length;
        return new SqlToken(SqlTokenKind.Symbol, symbol, start, i);
    }

    private static bool IsNamePart(char c) => char.IsLetterOrDigit(c) || c == '_';

    // The characters from i that are part of the token, which started at start.
    private static SqlToken Run(string sql, ref int i, int start, SqlTokenKind kind, Func<char, bool> part)
    {
        while (i < sql.Length && part(sql[i])) i++;
        return new SqlToken(kind, sql[start..i], start, i);
    }

    // A string, with or without N before it; '' inside is one quote. An unclosed one runs to the end.
    private static SqlToken ReadString(string sql, ref int i)
    {
        var start = i;
        i += sql[i] == '\'' ? 1 : 2;
        var value = new StringBuilder();
        while (i < sql.Length)
        {
            if (sql[i] != '\'')
            {
                value.Append(sql[i++]);
            }
            else if (At(sql, i + 1) == '\'')
            {
                value.Append('\'');
                i += 2;
            }
            else
            {
                i++;
                break;
            }
        }

        return new SqlToken(SqlTokenKind.String, value.ToString(), start, i);
    }

    // A name in [ ], " " or ` `. An unclosed one runs to the end.
    private static SqlToken ReadQuotedName(string sql, ref int i)
    {
        var start = i;
        var end = sql[i] == '[' ? ']' : sql[i];
        var close = sql.IndexOf(end, i + 1);
        close = close < 0 ? sql.Length : close;
        i = close + 1;
        return new SqlToken(SqlTokenKind.QuotedName, sql[(start + 1)..close], start, Math.Min(close + 1, sql.Length));
    }

    private static char At(string text, int index) => index < text.Length ? text[index] : '\0';

    /// <summary>The SQL between two tokens, on one line.</summary>
    internal static string Between(string sql, List<SqlToken> tokens, int first, int last) =>
        first > last ? string.Empty : Tidy(sql[tokens[first].Start..tokens[last].End]);

    internal static string Tidy(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Splits tokens at a word or symbol outside brackets, such as the commas of a column list.
    /// <paramref name="skip"/> can keep one from splitting, such as BETWEEN's AND.
    /// </summary>
    internal static List<(int First, int Last)> Split(List<SqlToken> tokens, int first, int last, Func<SqlToken, bool> at,
        Func<List<SqlToken>, int, bool>? skip = null)
    {
        var parts = new List<(int, int)>();
        var depth = 0;
        var start = first;
        var caseDepth = 0;
        for (var i = first; i <= last; i++)
        {
            var t = tokens[i];
            if (t.IsSymbol("(")) depth++;
            else if (t.IsSymbol(")")) depth--;
            else if (t.Is("CASE")) caseDepth++;
            else if (t.Is("END") && caseDepth > 0) caseDepth--;
            else if (depth == 0 && caseDepth == 0 && at(t) && !(skip?.Invoke(tokens, i) ?? false))
            {
                parts.Add((start, i - 1));
                start = i + 1;
            }
        }

        parts.Add((start, last));
        return parts;
    }

    /// <summary>True for the AND of a BETWEEN … AND …, which doesn't join two conditions.</summary>
    internal static bool IsBetweenAnd(List<SqlToken> tokens, int index)
    {
        var depth = 0;
        for (var i = index - 1; i >= 0; i--)
        {
            var t = tokens[i];
            if (t.IsSymbol(")")) depth++;
            else if (t.IsSymbol("(")) depth--;
            if (depth != 0) continue;
            if (t.Is("BETWEEN")) return true;
            if (t.Is("AND") || t.Is("OR") || t.Is("WHERE") || t.Is("ON") || t.Is("WHEN") || t.Is("HAVING")) return false;
        }

        return false;
    }
}

/// <summary>Reads one SQL expression from tokens.</summary>
internal sealed class SqlExprReader
{
    private static readonly HashSet<string> Comparisons = ["=", "<>", "!=", "<", ">", "<=", ">="];

    private readonly string _sql;
    private readonly List<SqlToken> _tokens;
    private readonly int _last;
    private int _at;

    private SqlExprReader(string sql, List<SqlToken> tokens, int first, int last)
    {
        _sql = sql;
        _tokens = tokens;
        _at = first;
        _last = last;
    }

    /// <summary>Reads the expression in tokens first to last. Anything left over makes it Raw.</summary>
    internal static SqlExpr Read(string sql, List<SqlToken> tokens, int first, int last)
    {
        if (first > last)
        {
            return new SqlExpr.Raw("it's empty") { Text = string.Empty };
        }

        var reader = new SqlExprReader(sql, tokens, first, last);
        try
        {
            var expr = reader.Or();
            return reader._at <= last
                ? new SqlExpr.Raw("it couldn't be read") { Text = SqlText.Between(sql, tokens, first, last) }
                : expr;
        }
        catch (FormatException)
        {
            return new SqlExpr.Raw("it couldn't be read") { Text = SqlText.Between(sql, tokens, first, last) };
        }
    }

    internal static SqlExpr Read(string sql) => Read(sql, SqlText.Tokens(sql));

    internal static SqlExpr Read(string sql, List<SqlToken> tokens) => Read(sql, tokens, 0, tokens.Count - 1);

    private bool More => _at <= _last;

    private SqlToken Peek(int ahead = 0) => _at + ahead <= _last ? _tokens[_at + ahead] : new SqlToken(SqlTokenKind.Symbol, "", 0, 0);

    private SqlToken Next() => More ? _tokens[_at++] : throw new FormatException("ran out");

    private void Expect(string symbol)
    {
        if (!Peek().IsSymbol(symbol)) throw new FormatException($"expected {symbol}");
        _at++;
    }

    private bool TakeWord(string word)
    {
        if (!Peek().Is(word)) return false;
        _at++;
        return true;
    }

    private SqlExpr Span(int first, SqlExpr expr) => expr with { Text = SqlText.Between(_sql, _tokens, first, _at - 1) };

    private SqlExpr Or()
    {
        var first = _at;
        var left = And();
        while (TakeWord("OR"))
        {
            left = Span(first, new SqlExpr.Binary("OR", left, And()));
        }

        return left;
    }

    private SqlExpr And()
    {
        var first = _at;
        var left = NotExpr();
        while (TakeWord("AND"))
        {
            left = Span(first, new SqlExpr.Binary("AND", left, NotExpr()));
        }

        return left;
    }

    private SqlExpr NotExpr()
    {
        var first = _at;
        if (TakeWord("NOT"))
        {
            return Span(first, new SqlExpr.Not(NotExpr()));
        }

        if (Peek().Is("EXISTS"))
        {
            SkipToEndOfExpression();
            return Span(first, new SqlExpr.Raw("EXISTS reads a subquery"));
        }

        return Predicate();
    }

    private SqlExpr Predicate()
    {
        var first = _at;
        var left = Additive();
        var t = Peek();
        if (t.Kind == SqlTokenKind.Symbol && Comparisons.Contains(t.Value))
        {
            _at++;
            var op = t.Value == "!=" ? "<>" : t.Value;
            return Span(first, new SqlExpr.Binary(op, left, Additive()));
        }

        if (TakeWord("IS"))
        {
            var negated = TakeWord("NOT");
            if (!TakeWord("NULL")) throw new FormatException("IS without NULL");
            return Span(first, new SqlExpr.IsNull(left, negated));
        }

        return Negatable(first, left);
    }

    // LIKE, IN or BETWEEN after the left side, each of which can have NOT before it.
    private SqlExpr Negatable(int first, SqlExpr left)
    {
        var not = Peek().Is("NOT") && (Peek(1).Is("LIKE") || Peek(1).Is("IN") || Peek(1).Is("BETWEEN"));
        if (not) _at++;
        if (TakeWord("LIKE"))
        {
            return Span(first, new SqlExpr.Like(left, Additive(), not));
        }

        if (TakeWord("IN"))
        {
            return InList(first, left, not);
        }

        if (TakeWord("BETWEEN"))
        {
            var low = Additive();
            if (!TakeWord("AND")) throw new FormatException("BETWEEN without AND");
            return Span(first, new SqlExpr.Between(left, low, Additive(), not));
        }

        if (not) throw new FormatException("NOT where it can't be");
        return left;
    }

    // After IN: a list of values in brackets, or a subquery, which is kept as raw text.
    private SqlExpr InList(int first, SqlExpr left, bool not)
    {
        Expect("(");
        if (Peek().Is("SELECT"))
        {
            SkipToClose();
            return Span(first, new SqlExpr.Raw("IN reads a subquery"));
        }

        var items = new List<SqlExpr> { Or() };
        while (Peek().IsSymbol(","))
        {
            _at++;
            items.Add(Or());
        }

        Expect(")");
        return Span(first, new SqlExpr.In(left, items, not));
    }

    private SqlExpr Additive()
    {
        var first = _at;
        var left = Multiplicative();
        while (Peek().Kind == SqlTokenKind.Symbol && Peek().Value is "+" or "-" or "||")
        {
            var op = Next().Value;
            left = Span(first, new SqlExpr.Binary(op, left, Multiplicative()));
        }

        return left;
    }

    private SqlExpr Multiplicative()
    {
        var first = _at;
        var left = Unary();
        while (Peek().Kind == SqlTokenKind.Symbol && Peek().Value is "*" or "/" or "%")
        {
            var op = Next().Value;
            left = Span(first, new SqlExpr.Binary(op, left, Unary()));
        }

        return left;
    }

    private SqlExpr Unary()
    {
        var first = _at;
        if (Peek().IsSymbol("-"))
        {
            _at++;
            return Span(first, new SqlExpr.Negate(Unary()));
        }

        if (Peek().IsSymbol("+"))
        {
            _at++;
        }

        var primary = Primary();
        // PostgreSQL's x::type cast.
        while (Peek().IsSymbol("::"))
        {
            _at++;
            var type = Next().Value;
            primary = Span(first, new SqlExpr.Cast(primary, type));
        }

        return primary;
    }

    private SqlExpr Primary()
    {
        var first = _at;
        var t = Next();
        switch (t.Kind)
        {
            case SqlTokenKind.Number:
                return Span(first, new SqlExpr.Number(t.Value));
            case SqlTokenKind.String:
                return Span(first, new SqlExpr.Str(t.Value));
            case SqlTokenKind.Parameter:
                return Span(first, new SqlExpr.Parameter(t.Value));
            case SqlTokenKind.Symbol when t.Value == "*":
                return Span(first, new SqlExpr.Star(null));
            case SqlTokenKind.Symbol when t.Value == "(":
                if (Peek().Is("SELECT") || Peek().Is("WITH"))
                {
                    _at--;
                    SkipToClose(skipOpen: true);
                    return Span(first, new SqlExpr.Raw("it's a subquery"));
                }

                var inner = Or();
                Expect(")");
                return Span(first, new SqlExpr.Parens(inner));
            case SqlTokenKind.Word when t.Is("NULL"):
                return Span(first, new SqlExpr.Null());
            case SqlTokenKind.Word when t.Is("TRUE") || t.Is("FALSE"):
                return Span(first, new SqlExpr.Bool(t.Is("TRUE")));
            case SqlTokenKind.Word when t.Is("CASE"):
                return Case(first);
            case SqlTokenKind.Word when t.Is("CAST") || t.Is("TRY_CAST"):
                return CastCall(first);
            case SqlTokenKind.Word or SqlTokenKind.QuotedName:
                return Name(first, t);
            default:
                throw new FormatException($"unexpected {t.Value}");
        }
    }

    // After CAST or TRY_CAST: (operand AS type), with the type kept as written.
    private SqlExpr CastCall(int first)
    {
        Expect("(");
        var operand = Or();
        if (!TakeWord("AS")) throw new FormatException("CAST without AS");
        var typeStart = _at;
        var depth = 0;
        while (More && !(depth == 0 && Peek().IsSymbol(")")))
        {
            if (Peek().IsSymbol("(")) depth++;
            if (Peek().IsSymbol(")")) depth--;
            _at++;
        }

        var type = SqlText.Between(_sql, _tokens, typeStart, _at - 1);
        Expect(")");
        return Span(first, new SqlExpr.Cast(operand, type));
    }

    private SqlExpr Name(int first, SqlToken t)
    {
        var parts = new List<string> { t.Value };
        while (Peek().IsSymbol("."))
        {
            _at++;
            var next = Next();
            if (next.IsSymbol("*"))
            {
                return Span(first, new SqlExpr.Star(parts[^1]));
            }

            parts.Add(next.Value);
        }

        if (Peek().IsSymbol("(") && parts.Count == 1)
        {
            _at++;
            return FunctionCall(first, parts[0].ToUpperInvariant());
        }

        // A keyword such as CURRENT_TIMESTAMP reads like a column; the writer tells them apart.
        var qualifier = parts.Count > 1 ? parts[^2] : null;
        return Span(first, new SqlExpr.Column(qualifier, parts[^1]));
    }

    // After a function's name and its "(": the arguments, then any OVER, WITHIN GROUP or FILTER.
    private SqlExpr FunctionCall(int first, string name)
    {
        var distinct = TakeWord("DISTINCT");
        var arguments = new List<SqlExpr>();
        var star = false;
        if (Peek().IsSymbol("*"))
        {
            _at++;
            star = true;
        }
        else if (!Peek().IsSymbol(")"))
        {
            // DATEADD(day, …) and friends take a date part first: keep it as a word.
            arguments.Add(Or());
            while (Peek().IsSymbol(","))
            {
                _at++;
                arguments.Add(Or());
            }
        }

        Expect(")");
        var windowed = false;
        if (Peek().Is("OVER") || Peek().Is("WITHIN") || Peek().Is("FILTER"))
        {
            _at++;
            if (Peek().Is("GROUP")) _at++;
            SkipToClose(skipOpen: true);
            windowed = true;
        }

        return Span(first, new SqlExpr.Call(name, arguments, distinct, star, windowed));
    }

    private SqlExpr Case(int first)
    {
        SqlExpr? subject = null;
        if (!Peek().Is("WHEN")) subject = Or();
        var whens = new List<(SqlExpr, SqlExpr)>();
        while (TakeWord("WHEN"))
        {
            var when = Or();
            if (!TakeWord("THEN")) throw new FormatException("WHEN without THEN");
            whens.Add((when, Or()));
        }

        SqlExpr? otherwise = TakeWord("ELSE") ? Or() : null;
        if (!TakeWord("END")) throw new FormatException("CASE without END");
        return Span(first, new SqlExpr.Case(subject, whens, otherwise));
    }

    private void SkipToClose(bool skipOpen = false)
    {
        if (skipOpen) Expect("(");
        var depth = 1;
        while (More && depth > 0)
        {
            var t = Next();
            if (t.IsSymbol("(")) depth++;
            if (t.IsSymbol(")")) depth--;
        }
    }

    private void SkipToEndOfExpression()
    {
        _at++;
        if (Peek().IsSymbol("(")) SkipToClose(skipOpen: true);
    }

    /// <summary>A SQL number as a C# literal: 1000 stays 1000, 12.5 becomes 12.5m.</summary>
    internal static string CSharpNumber(string value) =>
        value.Contains('.', StringComparison.Ordinal) ? value + "m" : value;

    internal static string Normalize(string text) => SqlText.Tidy(text).ToUpperInvariant().Replace("[", "", StringComparison.Ordinal)
        .Replace("]", "", StringComparison.Ordinal).Replace("\"", "", StringComparison.Ordinal);

}
