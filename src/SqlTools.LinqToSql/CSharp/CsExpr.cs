namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>A part of the SQL that LINQ can't express, and why (#68).</summary>
internal sealed class NotInLinqException(string reason) : Exception(reason);

/// <summary>Where the tables' rows are in the C#: <c>c</c> in query syntax, <c>x.c</c> after a join in method syntax.</summary>
internal sealed class RowScope
{
    public Dictionary<string, string> Rows { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The row for a column with no table name before it: the first table's.</summary>
    public string? Default { get; set; }

    /// <summary>Tables in the SQL that the LINQ leaves out.</summary>
    public HashSet<string> Missing { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>A GROUP BY's group in the C#: its name, its key's parts, and how to reach a row in it.</summary>
internal sealed class GroupScope
{
    public required string Name { get; init; }

    public required List<(SqlExpr Expr, string Path)> Keys { get; init; }

    /// <summary>The lambda parameter for a row in the group, such as <c>o</c> in <c>g.Sum(o => o.Total)</c>.</summary>
    public required string Element { get; init; }

    public required RowScope ElementRows { get; init; }
}

/// <summary>Writes a SQL expression as C# for LINQ, or throws <see cref="NotInLinqException"/>.</summary>
internal sealed class CsExpr(RowScope rows, GroupScope? group, Func<string, string> parameter)
{
    private static readonly HashSet<string> Aggregates = new(StringComparer.OrdinalIgnoreCase) { "COUNT", "COUNT_BIG", "SUM", "AVG", "MIN", "MAX" };

    /// <summary>True when the expression has COUNT, SUM, AVG, MIN or MAX outside a window.</summary>
    internal static bool HasAggregate(SqlExpr expr) =>
        Descendants(expr).Any(e => e is SqlExpr.Call { Windowed: false } call && Aggregates.Contains(call.Name));

    /// <summary>The table names or aliases the expression's columns name.</summary>
    internal static IEnumerable<string?> Qualifiers(SqlExpr expr) =>
        Descendants(expr).OfType<SqlExpr.Column>().Where(c => !IsKeyword(c)).Select(c => c.Qualifier);

    internal static IEnumerable<SqlExpr> Descendants(SqlExpr expr)
    {
        yield return expr;
        foreach (var child in Children(expr))
        {
            foreach (var e in Descendants(child)) yield return e;
        }
    }

    private static List<SqlExpr> Children(SqlExpr expr)
    {
        var children = new List<SqlExpr>();
        switch (expr)
        {
            case SqlExpr.Binary b:
                children.Add(b.Left);
                children.Add(b.Right);
                break;
            case SqlExpr.Not n:
                children.Add(n.Operand);
                break;
            case SqlExpr.Negate n:
                children.Add(n.Operand);
                break;
            case SqlExpr.IsNull i:
                children.Add(i.Operand);
                break;
            case SqlExpr.Like l:
                children.Add(l.Operand);
                children.Add(l.Pattern);
                break;
            case SqlExpr.In i:
                children.Add(i.Operand);
                children.AddRange(i.Items);
                break;
            case SqlExpr.Between b:
                children.Add(b.Operand);
                children.Add(b.Low);
                children.Add(b.High);
                break;
            case SqlExpr.Call c:
                children.AddRange(c.Arguments);
                break;
            case SqlExpr.Case c:
                if (c.Subject is not null) children.Add(c.Subject);
                foreach (var (when, then) in c.Whens)
                {
                    children.Add(when);
                    children.Add(then);
                }

                if (c.Else is not null) children.Add(c.Else);
                break;
            case SqlExpr.Cast c:
                children.Add(c.Operand);
                break;
            case SqlExpr.Parens p:
                children.Add(p.Inner);
                break;
        }

        return children;
    }

    private static bool IsKeyword(SqlExpr.Column column) =>
        column.Qualifier is null && column.Name.ToUpperInvariant() is "CURRENT_TIMESTAMP" or "CURRENT_DATE" or "SYSDATE" or "GETDATE";

    /// <summary>True when the two are the same SQL: the same text, or the same column.</summary>
    internal static bool Same(SqlExpr a, SqlExpr b)
    {
        if (a is SqlExpr.Parens pa) return Same(pa.Inner, b);
        if (b is SqlExpr.Parens pb) return Same(a, pb.Inner);
        if (a is SqlExpr.Column ca && b is SqlExpr.Column cb)
        {
            return string.Equals(ca.Name, cb.Name, StringComparison.OrdinalIgnoreCase)
                && (ca.Qualifier is null || cb.Qualifier is null || string.Equals(ca.Qualifier, cb.Qualifier, StringComparison.OrdinalIgnoreCase));
        }

        return SqlExprReader.Normalize(a.Text) == SqlExprReader.Normalize(b.Text);
    }

    public string Write(SqlExpr expr)
    {
        if (group is not null && group.Keys.FirstOrDefault(k => Same(k.Expr, expr)) is { Path: { } path })
        {
            return path;
        }

        return expr switch
        {
            SqlExpr.Column c => Column(c),
            SqlExpr.Star => throw new NotInLinqException("* can only be a whole row"),
            SqlExpr.Number n => SqlExprReader.CSharpNumber(n.Value),
            SqlExpr.Str s => CsText.String(s.Value),
            SqlExpr.Bool b => b.Value ? "true" : "false",
            SqlExpr.Null => "null",
            SqlExpr.Parameter p => parameter(p.Name),
            SqlExpr.Binary b => Binary(b),
            SqlExpr.Not n => "!" + Wrap(n.Operand, 9, alwaysUnlessSimple: true),
            SqlExpr.Negate n => "-" + Wrap(n.Operand, 9),
            SqlExpr.IsNull i => $"{Wrap(i.Operand, 3)} {(i.Negated ? "!=" : "==")} null",
            SqlExpr.Like l => Like(l),
            SqlExpr.In i => In(i),
            SqlExpr.Between b => Between(b),
            SqlExpr.Call c => Call(c),
            SqlExpr.Case c => Case(c),
            SqlExpr.Cast c => Cast(c),
            SqlExpr.Parens p => $"({Write(p.Inner)})",
            SqlExpr.Raw r => throw new NotInLinqException(r.Why),
            _ => throw new NotInLinqException("it couldn't be read"),
        };
    }

    private string Column(SqlExpr.Column column)
    {
        switch (column.Name.ToUpperInvariant())
        {
            case "CURRENT_TIMESTAMP" or "SYSDATE" or "GETDATE" when column.Qualifier is null:
                return "DateTime.Now";
            case "CURRENT_DATE" when column.Qualifier is null:
                return "DateTime.Today";
        }

        if (group is not null)
        {
            throw new NotInLinqException($"{column.Text} isn't in the GROUP BY");
        }

        if (column.Qualifier is { } qualifier)
        {
            if (rows.Missing.Contains(qualifier))
            {
                throw new NotInLinqException($"{qualifier} is a table the LINQ leaves out");
            }

            return $"{rows.Rows.GetValueOrDefault(qualifier) ?? CsText.Id(qualifier)}.{CsText.Id(column.Name)}";
        }

        return rows.Default is null ? CsText.Id(column.Name) : $"{rows.Default}.{CsText.Id(column.Name)}";
    }

    // C# precedence, higher binds tighter.
    private static int Precedence(SqlExpr expr) => expr switch
    {
        SqlExpr.Binary { Op: "OR" } => 1,
        SqlExpr.Binary { Op: "AND" } => 2,
        SqlExpr.Binary { Op: "=" or "<>" } or SqlExpr.IsNull => 4,
        SqlExpr.Binary { Op: "<" or ">" or "<=" or ">=" } => 5,
        SqlExpr.Binary { Op: "+" or "-" or "||" } => 6,
        SqlExpr.Binary { Op: "*" or "/" or "%" } => 7,
        SqlExpr.Not or SqlExpr.Negate => 8,
        SqlExpr.Case => 0,
        SqlExpr.Call { Name: "COALESCE" or "ISNULL" or "IFNULL" or "NVL" } => 0,
        SqlExpr.In or SqlExpr.Between => 10, // written in parentheses
        _ => 10,
    };

    private string Wrap(SqlExpr expr, int parent, bool alwaysUnlessSimple = false)
    {
        var text = Write(expr);
        var simple = expr is SqlExpr.Column or SqlExpr.Number or SqlExpr.Str or SqlExpr.Parameter or SqlExpr.Parens or SqlExpr.Null
            or SqlExpr.Bool or SqlExpr.In or SqlExpr.Between || (expr is SqlExpr.Call && Precedence(expr) == 10);
        return (alwaysUnlessSimple && !simple) || Precedence(expr) < parent ? $"({text})" : text;
    }

    private string Binary(SqlExpr.Binary b)
    {
        if (b.Op is "=" or "<>" && (b.Right is SqlExpr.Null || b.Left is SqlExpr.Null))
        {
            var operand = b.Right is SqlExpr.Null ? b.Left : b.Right;
            return $"{Wrap(operand, 5)} {(b.Op == "=" ? "==" : "!=")} null";
        }

        var op = b.Op switch
        {
            "=" => "==",
            "<>" => "!=",
            "AND" => "&&",
            "OR" => "||",
            "||" => "+",
            _ => b.Op,
        };
        var precedence = Precedence(b);
        return $"{Wrap(b.Left, precedence)} {op} {Wrap(b.Right, precedence + 1)}";
    }

    private string Like(SqlExpr.Like like)
    {
        var operand = Wrap(like.Operand, 9);
        var text = like.Pattern is SqlExpr.Str { Value: var pattern }
            ? LiteralLike(operand, pattern)
            : BuiltLike(operand, like.Pattern);
        return like.Negated ? "!" + text : text;
    }

    // LIKE 'abc%' and the like: a string method with the pattern's text.
    private static string LiteralLike(string operand, string pattern)
    {
        var inner = pattern.Trim('%');
        if (inner.IndexOfAny(['%', '_', '[']) >= 0)
        {
            throw new NotInLinqException("LIKE with _ or % inside the pattern has no LINQ form");
        }

        return (pattern.StartsWith('%'), pattern.EndsWith('%') && pattern.Length > 1) switch
        {
            (true, true) => $"{operand}.Contains({CsText.String(inner)})",
            (false, true) => $"{operand}.StartsWith({CsText.String(inner)})",
            (true, false) => $"{operand}.EndsWith({CsText.String(inner)})",
            _ => $"{operand} == {CsText.String(inner)}",
        };
    }

    // '%' + @name + '%', and its halves.
    private string BuiltLike(string operand, SqlExpr patternExpr)
    {
        var parts = Flatten(patternExpr).ToList();
        var starts = parts.Count > 1 && parts[0] is SqlExpr.Str { Value: "%" };
        var ends = parts.Count > 1 && parts[^1] is SqlExpr.Str { Value: "%" };
        var middle = parts.Skip(starts ? 1 : 0).Take(parts.Count - (starts ? 1 : 0) - (ends ? 1 : 0)).ToList();
        if (middle.Count != 1 || middle[0] is SqlExpr.Str)
        {
            throw new NotInLinqException("LIKE with this pattern has no LINQ form");
        }

        var value = Write(middle[0]);
        return (starts, ends) switch
        {
            (true, true) => $"{operand}.Contains({value})",
            (false, true) => $"{operand}.StartsWith({value})",
            (true, false) => $"{operand}.EndsWith({value})",
            _ => throw new NotInLinqException("LIKE with a pattern from a parameter has no LINQ form"),
        };
    }

    private static IEnumerable<SqlExpr> Flatten(SqlExpr expr)
    {
        if (expr is SqlExpr.Binary { Op: "+" or "||" } plus)
        {
            return Flatten(plus.Left).Concat(Flatten(plus.Right));
        }

        if (expr is SqlExpr.Call { Name: "CONCAT" } concat)
        {
            return concat.Arguments.SelectMany(Flatten);
        }

        return [expr];
    }

    private string In(SqlExpr.In @in)
    {
        var operand = Wrap(@in.Operand, 5);
        var parts = @in.Items.Select(i => $"{operand} {(@in.Negated ? "!=" : "==")} {Wrap(i, 5)}");
        return $"({string.Join(@in.Negated ? " && " : " || ", parts)})";
    }

    private string Between(SqlExpr.Between between)
    {
        var operand = Wrap(between.Operand, 6);
        return between.Negated
            ? $"({operand} < {Wrap(between.Low, 6)} || {operand} > {Wrap(between.High, 6)})"
            : $"({operand} >= {Wrap(between.Low, 6)} && {operand} <= {Wrap(between.High, 6)})";
    }

    private string Case(SqlExpr.Case @case)
    {
        var result = @case.Else is null ? "null" : Write(@case.Else);
        foreach (var (when, then) in @case.Whens.Reverse())
        {
            var test = @case.Subject is null ? Wrap(when, 1) : $"{Wrap(@case.Subject, 5)} == {Wrap(when, 5)}";
            result = $"{test} ? {Wrap(then, 1)} : {result}";
        }

        return result;
    }

    private string Cast(SqlExpr.Cast cast)
    {
        var type = cast.Type.Split('(')[0].Trim().ToUpperInvariant();
        var operand = Wrap(cast.Operand, 9);
        return type switch
        {
            "INT" or "INTEGER" or "SMALLINT" or "TINYINT" => $"(int){operand}",
            "BIGINT" => $"(long){operand}",
            "DECIMAL" or "NUMERIC" or "MONEY" or "NUMBER" => $"(decimal){operand}",
            "FLOAT" or "REAL" or "DOUBLE" => $"(double){operand}",
            "BIT" or "BOOLEAN" or "BOOL" => $"(bool){operand}",
            "DATE" => $"{operand}.Date",
            "DATETIME" or "DATETIME2" or "TIMESTAMP" => $"(DateTime){operand}",
            "VARCHAR" or "NVARCHAR" or "CHAR" or "NCHAR" or "TEXT" or "STRING" => $"{operand}.ToString()",
            _ => throw new NotInLinqException($"CAST to {cast.Type} has no LINQ form"),
        };
    }

    private string Call(SqlExpr.Call call)
    {
        if (call.Windowed)
        {
            throw new NotInLinqException("it's a window function, which LINQ to SQL has no form for");
        }

        if (Aggregates.Contains(call.Name))
        {
            return Aggregate(call);
        }

        var args = call.Arguments;
        string Arg(int i) => Wrap(Argument(call, i), 9);
        string Plain(int i) => Write(Argument(call, i));

        return call.Name switch
        {
            "UPPER" or "UCASE" => $"{Arg(0)}.ToUpper()",
            "LOWER" or "LCASE" => $"{Arg(0)}.ToLower()",
            "TRIM" => $"{Arg(0)}.Trim()",
            "LTRIM" => $"{Arg(0)}.TrimStart()",
            "RTRIM" => $"{Arg(0)}.TrimEnd()",
            "LEN" or "LENGTH" or "CHAR_LENGTH" => $"{Arg(0)}.Length",
            "SUBSTRING" or "SUBSTR" when args.Count == 3 => $"{Arg(0)}.Substring({Offset(args[1])}, {Plain(2)})",
            "LEFT" when args.Count == 2 => $"{Arg(0)}.Substring(0, {Plain(1)})",
            "REPLACE" when args.Count == 3 => $"{Arg(0)}.Replace({Plain(1)}, {Plain(2)})",
            "CONCAT" => string.Join(" + ", args.Select(a => Wrap(a, 7))),
            "COALESCE" or "ISNULL" or "IFNULL" or "NVL" when args.Count >= 2 => string.Join(" ?? ", args.Select(a => Wrap(a, 1))),
            "ABS" => $"Math.Abs({Plain(0)})",
            "ROUND" => args.Count > 1 ? $"Math.Round({Plain(0)}, {Plain(1)})" : $"Math.Round({Plain(0)})",
            "FLOOR" => $"Math.Floor({Plain(0)})",
            "CEILING" or "CEIL" => $"Math.Ceiling({Plain(0)})",
            "YEAR" => $"{Arg(0)}.Year",
            "MONTH" => $"{Arg(0)}.Month",
            "DAY" => $"{Arg(0)}.Day",
            "GETDATE" or "NOW" or "SYSDATETIME" or "CURRENT_TIMESTAMP" or "LOCALTIMESTAMP" => "DateTime.Now",
            "GETUTCDATE" or "SYSUTCDATETIME" => "DateTime.UtcNow",
            "DATEADD" when args.Count == 3 => $"{Wrap(args[2], 9)}.{AddPart(args[0])}({Plain(1)})",
            "DATEPART" when args.Count == 2 => $"{Wrap(args[1], 9)}.{Part(args[0])}",
            _ => throw new NotInLinqException($"{call.Name}(…) has no LINQ form here"),
        };
    }

    private static SqlExpr Argument(SqlExpr.Call call, int i) =>
        i < call.Arguments.Count ? call.Arguments[i] : throw new NotInLinqException($"{call.Name} needs more arguments");

    // SQL counts characters from 1, C# from 0.
    private string Offset(SqlExpr start) =>
        start is SqlExpr.Number { Value: var n } && int.TryParse(n, out var at) ? (at - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : $"{Wrap(start, 7)} - 1";

    private static string DatePart(SqlExpr part) => part switch
    {
        SqlExpr.Column { Qualifier: null } c => c.Name.ToUpperInvariant(),
        SqlExpr.Str s => s.Value.ToUpperInvariant(),
        _ => string.Empty,
    };

    private static string AddPart(SqlExpr part) => DatePart(part) switch
    {
        "YEAR" or "YY" or "YYYY" => "AddYears",
        "MONTH" or "MM" or "M" => "AddMonths",
        "DAY" or "DD" or "D" or "DAYOFYEAR" or "DY" or "Y" => "AddDays",
        "WEEK" or "WK" or "WW" => throw new NotInLinqException("DATEADD by weeks: write AddDays(7 * n)"),
        "HOUR" or "HH" => "AddHours",
        "MINUTE" or "MI" or "N" => "AddMinutes",
        "SECOND" or "SS" or "S" => "AddSeconds",
        _ => throw new NotInLinqException("DATEADD with this date part has no LINQ form"),
    };

    private static string Part(SqlExpr part) => DatePart(part) switch
    {
        "YEAR" or "YY" or "YYYY" => "Year",
        "MONTH" or "MM" or "M" => "Month",
        "DAY" or "DD" or "D" => "Day",
        "HOUR" or "HH" => "Hour",
        "MINUTE" or "MI" or "N" => "Minute",
        "SECOND" or "SS" or "S" => "Second",
        "DAYOFYEAR" or "DY" or "Y" => "DayOfYear",
        _ => throw new NotInLinqException("DATEPART with this date part has no LINQ form"),
    };

    private string Aggregate(SqlExpr.Call call)
    {
        if (group is null)
        {
            throw new NotInLinqException($"{call.Name} needs a group");
        }

        var element = new CsExpr(group.ElementRows, null, parameter);
        var g = group.Name;
        var p = group.Element;
        var method = call.Name switch
        {
            "SUM" => "Sum",
            "AVG" => "Average",
            "MIN" => "Min",
            "MAX" => "Max",
            _ => "Count",
        };

        if (call.StarArgument || (method == "Count" && call.Arguments is [SqlExpr.Number or SqlExpr.Str] && !call.Distinct))
        {
            return method == "Count" ? $"{g}.Count()" : throw new NotInLinqException($"{call.Name}(*) has no LINQ form");
        }

        if (call.Arguments.Count != 1)
        {
            throw new NotInLinqException($"{call.Name} with {call.Arguments.Count} arguments has no LINQ form");
        }

        var value = element.Write(call.Arguments[0]);
        if (call.Distinct)
        {
            return $"{g}.Select({p} => {value}).Distinct().{method}()";
        }

        return method == "Count"
            ? $"{g}.Count({p} => {element.Wrap(call.Arguments[0], 5)} != null)"
            : $"{g}.{method}({p} => {value})";
    }
}
