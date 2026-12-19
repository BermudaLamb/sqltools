namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>Reads the names of the tables in a FROM clause (#253). See <see cref="SqlUtils.TableNames"/>.</summary>
internal sealed class TableNameReader(string sql, SqlTextRules rules)
{
    private const string Comma = ",";
    private const string Open = "(";
    private const string Close = ")";

    // After a comma these start the rest of a query, not another table.
    private static readonly HashSet<string> AfterFrom = ["WHERE", "GROUP", "HAVING", "ORDER", "LIMIT", "WINDOW", "QUALIFY"];
    private static readonly HashSet<string> SetOperations = ["UNION", "INTERSECT", "EXCEPT", "MINUS"];
    private static readonly HashSet<string> Joins = ["JOIN", "APPLY", "STRAIGHT_JOIN"];
    private static readonly HashSet<string> BeforeTable = ["LATERAL", "ONLY", "TABLE"];

    // What can follow FOR inside a FROM: FOR SYSTEM_TIME, and MySQL's USE INDEX FOR JOIN. Any other is FOR JSON or a lock.
    private static readonly HashSet<string> AfterFor = ["SYSTEM_TIME", "PORTION", "JOIN", "ORDER", "GROUP"];

    private readonly List<string> _names = [];
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly Stack<Level> _levels = new([new Level { IsTableList = true, NeedsTable = true }]);
    private string _previous = string.Empty;

    /// <summary>The names, each once, in order.</summary>
    internal List<string> Read()
    {
        foreach (var token in Tokens())
        {
            var upper = token.ToUpperInvariant();

            // Another query's tables aren't this FROM's.
            if (_levels.Count == 1 && SetOperations.Contains(upper)) break;

            Step(token, upper, _levels.Peek());
            _previous = upper;
        }

        return _names;
    }

    private void Step(string token, string upper, Level level)
    {
        switch (upper)
        {
            case Comma:
                level.NeedsTable = level.IsTableList;
                break;
            case Open:
                // Where a table is needed it holds a subquery or a join, and anywhere else a function's arguments and the like.
                _levels.Push(new Level { IsTableList = level.NeedsTable, NeedsTable = level.NeedsTable });
                level.NeedsTable = false;
                break;
            case Close:
                if (_levels.Count > 1) _levels.Pop();
                break;
            default:
                StepWord(token, upper, level);
                break;
        }
    }

    private void StepWord(string token, string upper, Level level)
    {
        if (_previous == "FOR")
        {
            if (!AfterFor.Contains(upper)) level.EndTables();
        }
        else if (upper == "SELECT")
        {
            level.IsQuery = true;
            level.EndTables();
        }
        else if (upper == "FROM")
        {
            // Not EXTRACT(YEAR FROM x), or IS DISTINCT FROM x.
            if (level.IsQuery && _previous != "DISTINCT") level.IsTableList = level.NeedsTable = true;
        }
        else if (Joins.Contains(upper))
        {
            level.NeedsTable = level.IsTableList;
        }
        else if (AfterFrom.Contains(upper) || SetOperations.Contains(upper))
        {
            level.EndTables();
        }
        else if (level.NeedsTable && !BeforeTable.Contains(upper))
        {
            StepTable(token, upper, level);
        }
    }

    private void StepTable(string token, string upper, Level level)
    {
        if (upper is "WITH" or "VALUES")
        {
            level.EndTables();
            return;
        }

        level.NeedsTable = false;

        // [dbo].[Orders] and dbo.Orders are one table.
        if (_seen.Add(string.Concat(token.Where(c => c is not ('[' or ']' or '"' or '`'))))) _names.Add(token);
    }

    // The names and words, whole with their quotes and dots, and the commas and brackets. Comments are left out.
    private IEnumerable<string> Tokens()
    {
        var quoted = SqlTextSpans.Find(sql, rules).ToDictionary(span => span.Start);
        var start = 0;
        while (start < sql.Length)
        {
            var end = start;
            while (NextInName(end, quoted) is var next && next > end) end = next;

            if (end > start)
            {
                yield return sql[start..end];
                start = end;
            }
            else if (quoted.TryGetValue(start, out var comment))
            {
                start = comment.End;
            }
            else
            {
                if (sql[start] is ',' or '(' or ')') yield return sql[start].ToString();
                start++;
            }
        }
    }

    // Where the name goes on after the part at i: a quoted name or a character, or i when it doesn't.
    private int NextInName(int i, Dictionary<int, SqlTextSpan> quoted)
    {
        if (i >= sql.Length) return i;
        if (quoted.TryGetValue(i, out var span)) return span.IsComment ? i : span.End;

        // GoogleSQL's project names can have dashes: my-project.sales.orders.
        if (rules.HasFlag(SqlTextRules.GoogleSql) && SqlTextSpans.EndOfDialectText(sql, i, rules) is var end && end > i) return end;
        return char.IsLetterOrDigit(sql[i]) || sql[i] is '_' or '.' or '$' or '#' or '@' ? i + 1 : i;
    }

    // One level of brackets.
    private sealed class Level
    {
        /// <summary>Whether it has a SELECT, so a FROM in it has tables.</summary>
        internal bool IsQuery { get; set; }

        /// <summary>Whether it's in a FROM's tables, where a comma or a JOIN brings another.</summary>
        internal bool IsTableList { get; set; }

        /// <summary>Whether the next name is a table.</summary>
        internal bool NeedsTable { get; set; }

        internal void EndTables() => IsTableList = NeedsTable = false;
    }
}
