using SqlServerQueryBreakdown = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>How a table joins the ones before it.</summary>
internal enum JoinKind
{
    First,
    Inner,
    Left,
    Cross,
}

/// <summary>A table in the FROM clause, by the name LINQ would use and its alias.</summary>
/// <remarks><c>Range</c> is its range variable in C#: the alias, or for a table with none, a letter, as <c>o</c> for Orders.</remarks>
internal sealed record SqlSource(string Table, string Alias, JoinKind Kind, SqlExpr? On, string Text, string Range, string? Schema = null);

/// <summary>A SELECT item and the name SQL gives it, if any.</summary>
internal sealed record SqlSelectItem(SqlExpr Expr, string? Alias);

/// <summary>An ORDER BY item.</summary>
internal sealed record SqlOrderItem(SqlExpr Expr, bool Descending);

/// <summary>
/// One SELECT read from a breakdown's clause texts (#68): its tables, conditions, grouping, columns
/// and order, with what can't be written in LINQ kept aside as notes.
/// </summary>
internal sealed class SqlQueryModel
{
    private static readonly HashSet<string> NotAlias = new(StringComparer.OrdinalIgnoreCase)
    {
        "JOIN", "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS", "ON", "WHERE", "WITH", "APPLY", "GROUP", "ORDER",
        "UNION", "EXCEPT", "INTERSECT", "END", "NULL", "TRUE", "FALSE", "AND", "OR", "NOT", "IS", "LIKE", "IN",
        "BETWEEN", "THEN", "ELSE", "WHEN", "ASC", "DESC", "LIMIT", "OFFSET", "FETCH",
    };

    public List<SqlSource> Sources { get; } = [];

    public List<SqlExpr> Where { get; } = [];

    public List<SqlExpr> GroupBy { get; } = [];

    public List<SqlExpr> Having { get; } = [];

    public List<SqlSelectItem> Select { get; } = [];

    public List<SqlOrderItem> OrderBy { get; } = [];

    public bool Distinct { get; private set; }

    public SqlExpr? Take { get; private set; }

    public SqlExpr? Skip { get; private set; }

    /// <summary>Parts of the SQL with no LINQ form, as "Not in LINQ" notes.</summary>
    public List<string> Notes { get; } = [];

    /// <summary>Aliases of tables that are in the SQL but not in the LINQ, such as a RIGHT JOIN's.</summary>
    public HashSet<string> Missing { get; } = new(StringComparer.OrdinalIgnoreCase);

    // ORDER BY's text with OFFSET n ROWS and FETCH NEXT m ROWS ONLY after it, as ReadOrderBy reads them.
    private static string? OrderByWithPaging(SqlServerQueryBreakdown query)
    {
        var parts = new List<string>();
        if (query.IsUsingOrderByClause) parts.Add(query.OrderByClause.Clause!);
        if (query.IsUsingOffsetClause) parts.Add($"OFFSET {query.OffsetClause.Clause} ROWS");
        if (query.IsUsingFetchClause) parts.Add($"FETCH NEXT {query.FetchClause.Clause} ROWS ONLY");
        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    /// <summary>Reads a parsed query; its OFFSET and FETCH clauses (#190, #191) are read as ORDER BY's paging.</summary>
    public static SqlQueryModel Read(SqlServerQueryBreakdown query) =>
        Read(query.SelectClause.Clause, query.FromClause.Clause, query.WhereClause.Clause,
            query.GroupByClause.Clause, query.HavingClause.Clause, OrderByWithPaging(query));

    public static SqlQueryModel Read(string? select, string? from, string? where, string? groupBy, string? having, string? orderBy)
    {
        var model = new SqlQueryModel();
        model.ReadFrom(from ?? string.Empty);
        model.ReadSelect(select ?? "*");
        if (!string.IsNullOrWhiteSpace(where)) model.Where.AddRange(Conjuncts(Expression(where, "WHERE", model)));
        if (!string.IsNullOrWhiteSpace(groupBy)) ReadList(groupBy, model.GroupBy);
        if (!string.IsNullOrWhiteSpace(having)) model.Having.AddRange(Conjuncts(Expression(having, "HAVING", model)));
        if (!string.IsNullOrWhiteSpace(orderBy)) model.ReadOrderBy(orderBy);
        return model;
    }

    /// <summary>Splits a condition at its top-level ANDs, so each part can be written, or not, on its own.</summary>
    internal static IEnumerable<SqlExpr> Conjuncts(SqlExpr? condition)
    {
        if (condition is null) yield break;
        var inner = condition is SqlExpr.Parens { Inner: SqlExpr.Binary { Op: "AND" } } parens ? parens.Inner : condition;
        if (inner is SqlExpr.Binary { Op: "AND" } and)
        {
            foreach (var part in Conjuncts(and.Left)) yield return part;
            foreach (var part in Conjuncts(and.Right)) yield return part;
        }
        else
        {
            yield return condition;
        }
    }

    private static SqlExpr? Expression(string sql, string clause, SqlQueryModel model)
    {
        var tokens = SqlText.Tokens(sql);
        if (HasSetOperator(tokens))
        {
            model.Notes.Add($"{clause} {SqlText.Tidy(sql)} (it has UNION, EXCEPT or INTERSECT)");
            return null;
        }

        return SqlExprReader.Read(sql, tokens);
    }

    private static bool HasSetOperator(List<SqlToken> tokens)
    {
        var depth = 0;
        foreach (var t in tokens)
        {
            if (t.IsSymbol("(")) depth++;
            else if (t.IsSymbol(")")) depth--;
            else if (depth == 0 && (t.Is("UNION") || t.Is("EXCEPT") || t.Is("INTERSECT") || t.Is("MINUS"))) return true;
        }

        return false;
    }

    private static void ReadList(string sql, List<SqlExpr> into)
    {
        var tokens = SqlText.Tokens(sql);
        foreach (var (first, last) in SqlText.Split(tokens, 0, tokens.Count - 1, t => t.IsSymbol(",")))
        {
            if (first > last) continue;
            into.Add(SqlExprReader.Read(sql, tokens, first, last));
        }

    }

    private void ReadSelect(string sql)
    {
        var tokens = SqlText.Tokens(sql);
        var at = 0;
        if (at < tokens.Count && tokens[at].Is("ALL")) at++;
        if (at < tokens.Count && tokens[at].Is("DISTINCT"))
        {
            Distinct = true;
            at++;
        }

        if (at < tokens.Count && tokens[at].Is("TOP"))
        {
            at = ReadTop(sql, tokens, at);
        }

        if (HasSetOperator(tokens))
        {
            Notes.Add($"SELECT {SqlText.Tidy(sql)} (it has UNION, EXCEPT or INTERSECT)");
        }

        foreach (var (first, last) in SqlText.Split(tokens, at, tokens.Count - 1, t => t.IsSymbol(",")))
        {
            if (first > last) continue;
            Select.Add(SelectItem(sql, tokens, first, last));
        }
    }

    // TOP n or TOP (n) into Take; TOP … PERCENT and WITH TIES become a note instead. Returns where the select list starts.
    private int ReadTop(string sql, List<SqlToken> tokens, int at)
    {
        var start = at;
        at++;
        if (at < tokens.Count && tokens[at].IsSymbol("("))
        {
            var close = Close(tokens, at);
            Take = SqlExprReader.Read(sql, tokens, at + 1, close - 1);
            at = close + 1;
        }
        else if (at < tokens.Count)
        {
            Take = SqlExprReader.Read(sql, tokens, at, at);
            at++;
        }

        if (at < tokens.Count && (tokens[at].Is("PERCENT") || tokens[at].Is("WITH")))
        {
            var end = tokens[at].Is("WITH") ? at + 1 : at;
            Notes.Add($"{SqlText.Between(sql, tokens, start, end)} (LINQ's Take counts rows)");
            Take = null;
            at = end + 1;
        }

        return at;
    }

    private static SqlSelectItem SelectItem(string sql, List<SqlToken> tokens, int first, int last)
    {
        // Name = expression, SQL Server's other way to name a column.
        if (last - first >= 2 && tokens[first].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName && tokens[first + 1].IsSymbol("=")
            && !NotAlias.Contains(tokens[first].Value))
        {
            return new SqlSelectItem(SqlExprReader.Read(sql, tokens, first + 2, last), tokens[first].Value);
        }

        var depth = 0;
        for (var i = last; i > first; i--)
        {
            if (tokens[i].IsSymbol(")")) depth++;
            else if (tokens[i].IsSymbol("(")) depth--;
            else if (depth == 0 && tokens[i].Is("AS") && i == last - 1)
            {
                return new SqlSelectItem(SqlExprReader.Read(sql, tokens, first, i - 1), tokens[last].Value);
            }
        }

        if (EndsInAlias(tokens, first, last))
        {
            return new SqlSelectItem(SqlExprReader.Read(sql, tokens, first, last - 1), tokens[last].Value);
        }

        return new SqlSelectItem(SqlExprReader.Read(sql, tokens, first, last), null);
    }

    // An item whose last token is a bare alias, as in "o.Total total": a name after something that ends an expression.
    private static bool EndsInAlias(List<SqlToken> tokens, int first, int last)
    {
        if (last <= first)
        {
            return false;
        }

        var end = tokens[last];
        var before = tokens[last - 1];
        return (end.Kind == SqlTokenKind.QuotedName || (end.Kind == SqlTokenKind.Word && !NotAlias.Contains(end.Value)))
            && (before.Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName or SqlTokenKind.Number or SqlTokenKind.String or SqlTokenKind.Parameter
                || before.IsSymbol(")") || before.IsSymbol("*"))
            && !(before.Kind == SqlTokenKind.Word && NotAlias.Contains(before.Value) && !before.Is("END"));
    }

    private void ReadFrom(string sql)
    {
        var tokens = SqlText.Tokens(sql);
        var at = 0;
        while (at < tokens.Count)
        {
            var start = at;
            var join = new List<string>();
            if (start > 0)
            {
                at = ReadJoin(tokens, at, join);
            }

            var end = NextJoin(tokens, at);
            var text = SqlText.Between(sql, tokens, start, end - 1);
            var kind = join switch
            {
            [] => JoinKind.First,
            [","] or ["CROSS", "JOIN"] => JoinKind.Cross,
            ["JOIN"] or ["INNER", "JOIN"] => JoinKind.Inner,
            ["LEFT", "JOIN"] or ["LEFT", "OUTER", "JOIN"] => JoinKind.Left,
                _ => (JoinKind?)null,
            };

            ReadSource(sql, tokens, at, end - 1, kind, join, text);
            at = end;
        }
    }

    // The words that join the next source on, such as a comma or LEFT OUTER JOIN, into join; returns where the source starts.
    private static int ReadJoin(List<SqlToken> tokens, int at, List<string> join)
    {
        if (tokens[at].IsSymbol(","))
        {
            join.Add(",");
            return at + 1;
        }

        while (at < tokens.Count && tokens[at].Kind == SqlTokenKind.Word && !tokens[at].Is("JOIN") && !tokens[at].Is("APPLY"))
        {
            join.Add(tokens[at++].Value.ToUpperInvariant());
        }

        if (at < tokens.Count) join.Add(tokens[at++].Value.ToUpperInvariant());
        return at;
    }

    private void ReadSource(string sql, List<SqlToken> tokens, int at, int last, JoinKind? kind, List<string> join, string text)
    {
        string? why = kind is null ? $"LINQ has no {string.Join(' ', join)}" : null;
        var name = new List<string>();
        var nameWhy = ReadSourceName(tokens, ref at, last, name);
        why ??= nameWhy;
        var alias = ReadAlias(tokens, ref at, last);

        SqlExpr? on = null;
        if (at <= last && tokens[at].Is("ON"))
        {
            on = SqlExprReader.Read(sql, tokens, at + 1, last);
            at = last + 1;
        }

        if (name.Count == 0 || at <= last)
        {
            why ??= "it couldn't be read";
        }

        if (kind is JoinKind.Inner or JoinKind.Left && on is null)
        {
            why ??= "the join has no ON";
        }

        var named = alias is not null;
        alias ??= name.Count > 0 ? name[^1] : null;
        if (why is not null)
        {
            NoteUnread(kind, text, why, alias);
            return;
        }

        Sources.Add(new SqlSource(name[^1], alias!, kind!.Value, on, text, named ? CsText.Id(alias!) : Letter(alias!), name.Count > 1 ? name[^2] : null));
    }

    // A source LINQ can't read: a note saying why, and its alias marked missing so references to it are noted too.
    private void NoteUnread(JoinKind? kind, string text, string why, string? alias)
    {
        Notes.Add($"{(kind == JoinKind.First ? "FROM " : string.Empty)}{text} ({why})");
        if (alias is not null) Missing.Add(alias);
    }

    // Reads a source's dotted name into name, past any subquery or table-valued function's brackets, and
    // returns why LINQ can't read it, or null.
    private static string? ReadSourceName(List<SqlToken> tokens, ref int at, int last, List<string> name)
    {
        string? why = null;
        if (at <= last && tokens[at].IsSymbol("("))
        {
            at = Close(tokens, at) + 1;
            why = "it reads a subquery";
        }

        while (at <= last && tokens[at].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName && !NotAlias.Contains(tokens[at].Value))
        {
            name.Add(tokens[at++].Value);
            if (at <= last && tokens[at].IsSymbol(".")) at++;
            else break;
        }

        if (at <= last && tokens[at].IsSymbol("("))
        {
            at = Close(tokens, at) + 1;
            why ??= "it reads a table-valued function";
        }

        return why;
    }

    // [AS] alias, then past any table hints such as WITH (NOLOCK); null when there's no alias.
    private static string? ReadAlias(List<SqlToken> tokens, ref int at, int last)
    {
        if (at <= last && tokens[at].Is("AS")) at++;
        string? alias = null;
        if (at <= last && tokens[at].Kind is SqlTokenKind.Word or SqlTokenKind.QuotedName && !NotAlias.Contains(tokens[at].Value))
        {
            alias = tokens[at++].Value;
        }

        // Table hints: WITH (NOLOCK).
        if (at < last && tokens[at].Is("WITH") && tokens[at + 1].IsSymbol("("))
        {
            at = Close(tokens, at + 1) + 1;
        }

        return alias;
    }

    // A table with no alias gets a letter for its range variable, unique in the query: o for Orders.
    private string Letter(string table)
    {
        var used = Sources.Select(s => s.Range).ToHashSet(StringComparer.Ordinal);
        var letter = CsText.Variable(table)[..1];
        if (!char.IsLetter(letter[0])) letter = "t";
        var range = letter;
        for (var n = 2; used.Contains(range) || range is "g" or "x" or "db"; n++) range = letter + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return range;
    }

    /// <summary>The token after a join's ON condition: the next JOIN's first word, a comma, or the end.</summary>
    private static int NextJoin(List<SqlToken> tokens, int at)
    {
        var depth = 0;
        for (var i = at; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.IsSymbol("(")) depth++;
            else if (t.IsSymbol(")")) depth--;
            else if (depth == 0 && (t.IsSymbol(",") || t.Is("JOIN") || t.Is("INNER") || t.Is("FULL") || t.Is("CROSS")
                || t.Is("OUTER") || t.Is("APPLY") || ((t.Is("LEFT") || t.Is("RIGHT")) && !(i + 1 < tokens.Count && tokens[i + 1].IsSymbol("(")))))
            {
                // OUTER APPLY and CROSS APPLY start with OUTER or CROSS; LEFT OUTER JOIN with LEFT. LEFT(…) is a function.
                return i;
            }
        }

        return tokens.Count;
    }

    internal static int Close(List<SqlToken> tokens, int open)
    {
        var depth = 0;
        for (var i = open; i < tokens.Count; i++)
        {
            if (tokens[i].IsSymbol("(")) depth++;
            else if (tokens[i].IsSymbol(")") && --depth == 0) return i;
        }

        return tokens.Count - 1;
    }

    private void ReadOrderBy(string sql)
    {
        var tokens = SqlText.Tokens(sql);
        var end = PagingStart(tokens);
        foreach (var (first, last) in SqlText.Split(tokens, 0, end - 1, t => t.IsSymbol(",")))
        {
            if (first > last) continue;
            OrderBy.Add(OrderItem(sql, tokens, first, last));
        }

        ReadPaging(sql, tokens, end);
    }

    // Where OFFSET, LIMIT or FETCH starts, outside brackets; the end when there's none.
    private static int PagingStart(List<SqlToken> tokens)
    {
        var depth = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].IsSymbol("(")) depth++;
            else if (tokens[i].IsSymbol(")")) depth--;
            else if (depth == 0 && (tokens[i].Is("OFFSET") || tokens[i].Is("LIMIT") || tokens[i].Is("FETCH"))) return i;
        }

        return tokens.Count;
    }

    // One ORDER BY item: its expression and direction. NULLS FIRST or LAST becomes a note.
    private SqlOrderItem OrderItem(string sql, List<SqlToken> tokens, int first, int last)
    {
        var to = last;
        var descending = false;
        if (tokens[to].Is("DESC"))
        {
            descending = true;
            to--;
        }
        else if (tokens[to].Is("ASC"))
        {
            to--;
        }

        if (to - 1 > first && tokens[to - 1].Is("NULLS"))
        {
            Notes.Add($"ORDER BY {SqlText.Between(sql, tokens, first, last)} (LINQ has no NULLS FIRST or LAST)");
            to -= 2;
            if (tokens[to].Is("DESC")) { descending = true; to--; }
            else if (tokens[to].Is("ASC")) to--;
        }

        return new SqlOrderItem(SqlExprReader.Read(sql, tokens, first, to), descending);
    }

    // OFFSET n ROWS FETCH NEXT m ROWS ONLY, or LIMIT m OFFSET n, into Skip and Take.
    private void ReadPaging(string sql, List<SqlToken> tokens, int end)
    {
        var at = end;
        while (at < tokens.Count)
        {
            if (tokens[at].Is("OFFSET"))
            {
                at = ReadOffset(sql, tokens, at);
            }
            else if (tokens[at].Is("FETCH"))
            {
                at = ReadFetch(sql, tokens, at);
            }
            else if (tokens[at].Is("LIMIT"))
            {
                var stop = Find(tokens, at + 1, "OFFSET");
                if (!(stop == at + 2 && tokens[at + 1].Is("ALL")))
                {
                    Take = SqlExprReader.Read(sql, tokens, at + 1, stop - 1);
                }

                at = stop;
            }
            else
            {
                Notes.Add($"ORDER BY {SqlText.Between(sql, tokens, at, tokens.Count - 1)} (it couldn't be read)");
                break;
            }
        }
    }

    // OFFSET n [ROWS] into Skip; returns where reading goes on.
    private int ReadOffset(string sql, List<SqlToken> tokens, int at)
    {
        var stop = Find(tokens, at + 1, "ROWS", "ROW", "FETCH", "LIMIT");
        Skip = SqlExprReader.Read(sql, tokens, at + 1, stop - 1);
        at = stop;
        if (at < tokens.Count && (tokens[at].Is("ROWS") || tokens[at].Is("ROW"))) at++;
        return at;
    }

    // FETCH NEXT|FIRST m ROWS ONLY into Take; returns where reading goes on.
    private int ReadFetch(string sql, List<SqlToken> tokens, int at)
    {
        var from = at + 2; // FETCH NEXT|FIRST
        var stop = Find(tokens, from, "ROWS", "ROW", "ONLY");
        Take = SqlExprReader.Read(sql, tokens, from, stop - 1);
        at = Find(tokens, stop, "OFFSET", "LIMIT");
        if (at < tokens.Count && tokens[at].Is("ONLY")) at++;
        while (at < tokens.Count && !tokens[at].Is("OFFSET") && !tokens[at].Is("LIMIT")) at++;
        return at;
    }

    private static int Find(List<SqlToken> tokens, int from, params string[] words)
    {
        for (var i = from; i < tokens.Count; i++)
        {
            if (words.Any(w => tokens[i].Is(w))) return i;
        }

        return tokens.Count;
    }
}
