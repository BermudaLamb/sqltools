namespace SqlTools.Breakdowns.LinqToSql;

public partial class LinqQueryBreakdown
{
    /// <summary>
    /// Reads a LINQ query written as C# text, in query syntax or method syntax, into its clauses (#65).
    /// The C# is parsed, never compiled or run.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The last statement is the query. Statements before it can only set variables to values: numbers,
    /// text, <c>true</c>, <c>false</c> or <c>new DateTime(…)</c>. A variable the query uses becomes a
    /// parameter, so <c>o.OrderDate &gt;= since</c> reads as <c>o.OrderDate &gt;= @since</c>, with the
    /// variable's value when the C# sets one.
    /// </para>
    /// <para>
    /// Tables and columns are read by name, with no classes needed: <c>db.Customers</c>,
    /// <c>context.Customers</c>, <c>Customers</c> and <c>db.Set&lt;Customer&gt;()</c> are table
    /// <c>Customers</c>, and in <c>c =&gt; c.Name</c>, <c>c.Name</c> is its column <c>Name</c>.
    /// </para>
    /// <para>
    /// Only an allow-list of syntax is read: <c>from</c>, <c>join</c>, <c>let</c>, <c>where</c>,
    /// <c>orderby</c>, <c>group … by … into</c> and <c>select</c>; the methods <c>Where</c>, <c>Select</c>,
    /// <c>OrderBy</c>, <c>ThenBy</c> and their <c>Descending</c> forms, <c>Join</c>, <c>GroupBy</c>,
    /// <c>Distinct</c>, <c>Take</c>, <c>Skip</c>, <c>Count</c>, <c>First</c>, <c>Single</c>, <c>Sum</c>,
    /// <c>Average</c>, <c>Min</c> and <c>Max</c>; lambdas, member access, literals, operators, anonymous
    /// objects, and the string methods <c>Contains</c>, <c>StartsWith</c>, <c>EndsWith</c>,
    /// <c>ToUpper</c>, <c>ToLower</c> and <c>Trim</c>. Anything else, such as <c>File.Exists(…)</c>, is
    /// refused with its line.
    /// </para>
    /// <para>The SQL is SQL Server's: <c>Take</c> is <c>TOP</c>, and <c>Skip</c> is <c>OFFSET … ROWS</c>.</para>
    /// </remarks>
    /// <param name="csharp">The C#.</param>
    /// <returns>The query's breakdown.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="csharp"/> is null.</exception>
    /// <exception cref="CSharpQueryException">The C# has a syntax error, or uses syntax that isn't read.</exception>
    /// <example>
    /// <code>
    /// var query = LinqQueryBreakdown.Parse("""
    ///     var since = new DateTime(2024, 1, 1);
    ///     from o in db.Orders where o.OrderDate >= since select new { o.OrderId, o.Total }
    ///     """);
    /// // SELECT o.OrderId, o.Total FROM Orders o WHERE o.OrderDate >= @since
    /// </code>
    /// </example>
    public static new LinqQueryBreakdown Parse(string csharp)
    {
        var clauses = LinqText.Read(csharp);
        var breakdown = new LinqQueryBreakdown
        {
            IsMethodSyntax = !clauses.QuerySyntax,
        };
        breakdown.SelectClause.Clause = clauses.Select;
        breakdown.FromClause.Clause = clauses.From;
        breakdown.WhereClause.Clause = clauses.Where;
        breakdown.GroupByClause.Clause = clauses.GroupBy;
        breakdown.HavingClause.Clause = clauses.Having;
        breakdown.OrderByClause.Clause = clauses.OrderBy;
        breakdown.OffsetClause.Clause = clauses.Offset;
        breakdown.FetchClause.Clause = clauses.Fetch;
        foreach (var (name, value) in clauses.Parameters)
        {
            if (value is not null)
            {
                breakdown.AddParameter(name, value);
            }
        }

        return breakdown;
    }

    /// <summary>
    /// Tries to read a LINQ query written as C# text. See <see cref="Parse(string)"/> for what's read.
    /// </summary>
    /// <param name="csharp">The C#.</param>
    /// <param name="result">The query's breakdown, or null when it can't be read.</param>
    /// <param name="errorMessage">Why it can't be read, starting with the line, or null.</param>
    /// <returns>True when the C# was read.</returns>
    public static bool TryParse(string csharp, out LinqQueryBreakdown? result, out string? errorMessage)
    {
        try
        {
            result = Parse(csharp);
            errorMessage = null;
            return true;
        }
        catch (CSharpQueryException ex)
        {
            result = null;
            errorMessage = ex.Message;
            return false;
        }
    }
}
