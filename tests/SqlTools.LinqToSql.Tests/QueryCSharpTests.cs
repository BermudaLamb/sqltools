using SqlTools.Breakdowns.LinqToSql;
using SqlServerQuery = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.LinqToSql.Tests;

/// <summary>
/// Any query's breakdown written as C#: LINQ in query or method syntax, or QueryBreakdown code (#68).
/// </summary>
[TestFixture]
public class QueryCSharpTests
{
    private const string Joins = """
        SELECT c.CustomerId, c.Name, COUNT(o.OrderId) AS OrderCount, SUM(o.Total) AS Revenue
        FROM dbo.Customers c
        INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
        WHERE o.OrderDate >= @since
        GROUP BY c.CustomerId, c.Name
        HAVING SUM(o.Total) > 1000
        ORDER BY Revenue DESC
        """;

    private static SqlServerQuery Query(string sql) => SqlServerQuery.Parse(sql);

    private static string Linq(string sql, LinqSyntax syntax = LinqSyntax.Query) =>
        Query(sql).ToLinq(syntax).Code.ReplaceLineEndings("\n");

    private static string Body(string code) => code[code.IndexOf("var query", StringComparison.Ordinal)..];

    [Test]
    public void Writes_joins_a_group_and_having_in_query_syntax()
    {
        var code = Query(Joins).ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(code.IsComplete, Is.True, string.Join("; ", code.NotInLinq));
            Assert.That(code.Code, Does.StartWith("// The query as LINQ to SQL, in query syntax."));
            Assert.That(code.Code, Does.Contain("DateTime since = default; // @since: give it its value."));
            Assert.That(Body(code.Code), Is.EqualTo("""
                var query =
                    from c in db.Customers
                    join o in db.Orders on c.CustomerId equals o.CustomerId
                    where o.OrderDate >= since
                    group o by new { c.CustomerId, c.Name } into g
                    where g.Sum(o => o.Total) > 1000
                    orderby g.Sum(o => o.Total) descending
                    select new
                    {
                        g.Key.CustomerId,
                        g.Key.Name,
                        OrderCount = g.Count(o => o.OrderId != null),
                        Revenue = g.Sum(o => o.Total),
                    };
                """.ReplaceLineEndings("\n")));
        });
    }

    [Test]
    public void Writes_joins_a_group_and_having_in_method_syntax()
    {
        Assert.That(Body(Linq(Joins, LinqSyntax.Method)), Is.EqualTo("""
            var query = db.Customers
                .Join(db.Orders, c => c.CustomerId, o => o.CustomerId, (c, o) => new { c, o })
                .Where(x => x.o.OrderDate >= since)
                .GroupBy(x => new { x.c.CustomerId, x.c.Name })
                .Where(g => g.Sum(x => x.o.Total) > 1000)
                .OrderByDescending(g => g.Sum(x => x.o.Total))
                .Select(g => new
                {
                    g.Key.CustomerId,
                    g.Key.Name,
                    OrderCount = g.Count(x => x.o.OrderId != null),
                    Revenue = g.Sum(x => x.o.Total),
                });
            """.ReplaceLineEndings("\n")));
    }

    [TestCase(LinqSyntax.Query)]
    [TestCase(LinqSyntax.Method)]
    public void The_LINQ_reads_back_as_the_same_query(LinqSyntax syntax)
    {
        var code = Query(Joins).ToLinq(syntax);
        Assert.That(code.CanRead(), Is.True, code.Code);

        var read = LinqQueryBreakdown.Parse(code.Code);
        Assert.Multiple(() =>
        {
            Assert.That(read.WhereClause.Clause, Is.EqualTo("o.OrderDate >= @since"));
            Assert.That(read.GroupByClause.Clause, Is.EqualTo("c.CustomerId, c.Name"));
            Assert.That(read.HavingClause.Clause, Is.EqualTo("SUM(o.Total) > 1000"));
        });
    }

    // #122: the playground's joins example, where Customers know Orders and Orders know Shipments.
    private const string Shipments = """
        SELECT c.CustomerId, c.Name, COUNT(s.ShipmentId) AS ShipmentCount
        FROM dbo.Customers c
        INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
        INNER JOIN dbo.Shipments s ON s.OrderId = o.orderid
        GROUP BY c.CustomerId, c.Name
        """;

    private static string Navigations(string sql, LinqSyntax syntax = LinqSyntax.Query) =>
        Query(sql).ToLinq(syntax, LinqJoins.Navigation).Code.ReplaceLineEndings("\n");

    [Test]
    public void Walks_the_navigations_in_query_syntax()
    {
        Assert.That(Body(Navigations(Shipments)), Does.StartWith("""
            var query =
                from c in db.Customers
                from o in c.Orders
                from s in o.Shipments
                group s by new { c.CustomerId, c.Name } into g
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Walks_the_navigations_in_method_syntax()
    {
        Assert.That(Body(Navigations(Shipments, LinqSyntax.Method)), Does.StartWith("""
            var query = db.Customers
                .SelectMany(c => c.Orders, (c, o) => new { c, o })
                .SelectMany(x => x.o.Shipments, (x, s) => new { x.c, x.o, s })
                .GroupBy(x => new { x.c.CustomerId, x.c.Name })
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Joins_by_keys_unless_navigations_are_asked_for()
    {
        Assert.That(Linq(Shipments), Does.Contain("join o in db.Orders on c.CustomerId equals o.CustomerId"));
    }

    [Test]
    public void Walks_a_left_join_with_DefaultIfEmpty()
    {
        var sql = "SELECT c.Name, o.Total FROM Customers c LEFT JOIN Orders o ON o.CustomerId = c.CustomerId AND o.Total > 10";

        Assert.Multiple(() =>
        {
            Assert.That(Navigations(sql), Does.Contain("from o in c.Orders.Where(o => o.Total > 10).DefaultIfEmpty()"));
            Assert.That(Navigations(sql, LinqSyntax.Method), Does.Contain(
                ".SelectMany(c => c.Orders.Where(o => o.Total > 10).DefaultIfEmpty(), (c, o) => new { c, o })"));
        });
    }

    [TestCase("SELECT c.Name FROM Customers c JOIN Orders o ON o.CustomerId = c.Id", TestName = "A key EF's convention doesn't name")]
    [TestCase("SELECT o.Total FROM Orders o JOIN Customers c ON c.CustomerId = o.CustomerId", TestName = "From the foreign key's side")]
    [TestCase("SELECT a.Name FROM A a JOIN B b ON b.X = a.X AND b.Y = a.Y", TestName = "Two keys")]
    public void Keeps_a_join_with_no_navigation_that_reads_back(string sql)
    {
        Assert.That(Navigations(sql), Does.Contain(" join ").And.Not.Contain("from o in c.").And.Not.Contain("from c in o."));
    }

    [TestCase(LinqSyntax.Query)]
    [TestCase(LinqSyntax.Method)]
    public void The_navigations_read_back_as_the_same_joins(LinqSyntax syntax)
    {
        var code = Query(Shipments).ToLinq(syntax, LinqJoins.Navigation);
        Assert.That(code.CanRead(), Is.True, code.Code);

        var read = LinqQueryBreakdown.Parse(code.Code);
        Assert.That(read.FromClause.Clause?.ReplaceLineEndings("\n"), Is.EqualTo("""
            Customers c
            INNER JOIN Orders o ON c.CustomerId = o.CustomerId
            INNER JOIN Shipments s ON o.OrderId = s.OrderId
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Writes_a_simple_filter_and_order_with_the_row_as_it_is()
    {
        var sql = "SELECT * FROM dbo.Products p WHERE p.Price > 10 AND p.Name LIKE 'Choc%' ORDER BY p.Name";

        Assert.Multiple(() =>
        {
            Assert.That(Body(Linq(sql)), Is.EqualTo("""
                var query =
                    from p in db.Products
                    where p.Price > 10
                        && p.Name.StartsWith("Choc")
                    orderby p.Name
                    select p;
                """.ReplaceLineEndings("\n")));
            Assert.That(Body(Linq(sql, LinqSyntax.Method)), Is.EqualTo("""
                var query = db.Products
                    .Where(p => p.Price > 10 && p.Name.StartsWith("Choc"))
                    .OrderBy(p => p.Name);
                """.ReplaceLineEndings("\n")));
        });
    }

    [Test]
    public void Writes_top_and_distinct_as_Distinct_and_Take()
    {
        var code = Linq("SELECT DISTINCT TOP (10) c.City FROM Customers c ORDER BY c.City");

        Assert.That(Body(code), Is.EqualTo("""
            var query = (
                from c in db.Customers
                orderby c.City
                select new { c.City })
                .Distinct()
                .Take(10);
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Writes_offset_and_fetch_as_Skip_and_Take()
    {
        var code = Linq("SELECT o.OrderId FROM Orders o ORDER BY o.OrderDate DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", LinqSyntax.Method);

        Assert.That(code, Does.EndWith("""
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new { o.OrderId })
                .Skip(20)
                .Take(10);
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Writes_limit_and_offset_as_Skip_and_Take()
    {
        // #78: the playground's PostgreSQL and Snowflake paging examples. Needs #74's single LIMIT.
        const string tail = "\n    .Skip(20)\n    .Take(10);";
        var postgres = SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse(
            "SELECT u.id, u.email FROM public.users u WHERE u.status = 'active' ORDER BY u.created_at DESC LIMIT 10 OFFSET 20");
        var snowflake = SqlTools.Breakdowns.Snowflake.QueryBreakdown.Parse(
            "SELECT ORDER_ID, AMOUNT FROM ANALYTICS.PUBLIC.ORDERS WHERE AMOUNT > 0 ORDER BY ORDER_DATE DESC LIMIT 10 OFFSET 20", false);

        Assert.Multiple(() =>
        {
            foreach (var query in new SqlServerQuery[] { postgres, snowflake })
            {
                var code = query.ToLinq(LinqSyntax.Method);
                Assert.That(code.Code, Does.EndWith(tail), code.Code);
                Assert.That(code.NotInLinq, Is.Empty, code.Code);
            }
        });
    }

    [TestCase("c.Name LIKE '%son%'", "c.Name.Contains(\"son\")")]
    [TestCase("c.Name LIKE '%son'", "c.Name.EndsWith(\"son\")")]
    [TestCase("c.Name NOT LIKE 'A%'", "!c.Name.StartsWith(\"A\")")]
    [TestCase("c.Region IN ('North', 'South')", "(c.Region == \"North\" || c.Region == \"South\")")]
    [TestCase("c.Age BETWEEN 18 AND 65", "(c.Age >= 18 && c.Age <= 65)")]
    [TestCase("c.Email IS NULL", "c.Email == null")]
    [TestCase("c.Email IS NOT NULL", "c.Email != null")]
    [TestCase("(c.A = 1 OR c.B <> 2)", "(c.A == 1 || c.B != 2)")]
    [TestCase("UPPER(c.Name) = 'X'", "c.Name.ToUpper() == \"X\"")]
    [TestCase("YEAR(c.Joined) = 2024", "c.Joined.Year == 2024")]
    [TestCase("c.Joined >= DATEADD(day, -30, GETDATE())", "c.Joined >= DateTime.Now.AddDays(-30)")]
    [TestCase("COALESCE(c.Nick, c.Name) = 'Al'", "(c.Nick ?? c.Name) == \"Al\"")]
    [TestCase("c.Total * 2 + 1 > 10.5", "c.Total * 2 + 1 > 10.5m")]
    public void Writes_conditions_as_CSharp(string condition, string expected)
    {
        var code = Linq($"SELECT c.Name FROM Customers c WHERE {condition}");

        Assert.That(code, Does.Contain($"    where {expected}\n"));
    }

    [Test]
    public void Writes_a_left_join_with_DefaultIfEmpty()
    {
        var sql = "SELECT c.Name, o.Total FROM Customers c LEFT JOIN Orders o ON o.CustomerId = c.CustomerId";

        Assert.Multiple(() =>
        {
            Assert.That(Linq(sql), Does.Contain("""
                    join o in db.Orders on c.CustomerId equals o.CustomerId into oJoin
                    from o in oJoin.DefaultIfEmpty()
                """.ReplaceLineEndings("\n")));
            Assert.That(Linq(sql, LinqSyntax.Method), Does.Contain(
                ".GroupJoin(db.Orders, c => c.CustomerId, o => o.CustomerId, (c, oJoin) => new { c, oJoin })\n"
                + "    .SelectMany(x => x.oJoin.DefaultIfEmpty(), (x, o) => new { x.c, o })"));
        });
    }

    [Test]
    public void Writes_a_composite_join_key_as_anonymous_objects()
    {
        var code = Linq("SELECT a.Id FROM A a INNER JOIN B b ON b.X = a.X AND b.Y = a.Y");

        Assert.That(code, Does.Contain("join b in db.B on new { a.X, a.Y } equals new { b.X, b.Y }"));
    }

    [Test]
    public void Counts_without_a_group_by_as_one_group()
    {
        var code = Linq("SELECT COUNT(*) AS Total FROM Orders o WHERE o.Total > 0");

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    group o by 1 into g\n"));
            Assert.That(code, Does.Contain("    select new { Total = g.Count() };"));
        });
    }

    [Test]
    public void A_parameter_with_a_value_is_declared_with_it()
    {
        var query = Query("SELECT o.OrderId FROM Orders o WHERE o.OrderDate >= @since AND o.Total > @min");
        query.AddParameter("@since", new DateTime(2024, 1, 1));
        query.AddParameter("@min", 100);

        var code = query.ToLinq().Code;

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("var since = new DateTime(2024, 1, 1);"));
            Assert.That(code, Does.Contain("var min = 100;"));
            Assert.That(code, Does.Contain("where o.OrderDate >= since\n        && o.Total > min"));
        });
    }

    [Test]
    public void SQL_with_no_LINQ_form_is_noted_and_left_out()
    {
        var code = Query("""
            SELECT c.Name, ROW_NUMBER() OVER (ORDER BY c.Name) AS RowNo
            FROM Customers c
            RIGHT JOIN Regions r ON r.RegionId = c.RegionId
            """).ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(code.IsComplete, Is.False);
            Assert.That(code.NotInLinq, Has.Count.EqualTo(2));
            Assert.That(code.Code, Does.Contain("as far as LINQ goes"));
            Assert.That(code.Code, Does.Contain("// Not in LINQ: RIGHT JOIN Regions r ON r.RegionId = c.RegionId (LINQ has no RIGHT JOIN)"));
            Assert.That(code.Code, Does.Contain("// Not in LINQ: SELECT ROW_NUMBER() OVER (ORDER BY c.Name) AS RowNo (it's a window function"));
            Assert.That(code.Code, Does.Contain("select new { c.Name };"));
        });
    }

    [Test]
    public void A_recursive_CTE_is_written_as_far_as_LINQ_goes()
    {
        var code = Query("""
            WITH Org AS (
                SELECT e.EmployeeId, e.ManagerId, 0 AS Depth FROM dbo.Employees e WHERE e.ManagerId IS NULL
                UNION ALL
                SELECT e.EmployeeId, e.ManagerId, o.Depth + 1 FROM dbo.Employees e INNER JOIN Org o ON e.ManagerId = o.EmployeeId
            )
            SELECT o.EmployeeId, o.Depth FROM Org o
            """).ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(code.IsComplete, Is.False);
            Assert.That(code.Code, Does.Contain("// Not in LINQ:"));
            Assert.That(code.Code, Does.Contain("var org ="));
            Assert.That(code.Code, Does.Contain("from o in org"));
        });
    }

    [Test]
    public void A_CTE_becomes_a_variable_the_query_reads()
    {
        var code = Linq("""
            WITH Recent AS (SELECT o.CustomerId, o.Total FROM Orders o WHERE o.Total > 100)
            SELECT r.CustomerId FROM Recent r
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("var recent =\n    from o in db.Orders\n    where o.Total > 100\n    select new { o.CustomerId, o.Total };"));
            Assert.That(code, Does.Contain("var query =\n    from r in recent\n    select new { r.CustomerId };"));
        });
    }

    [Test]
    public void Writes_QueryBreakdown_code_that_reads_back_as_the_same_clauses()
    {
        var query = Query(Joins);
        query.AddParameter("@since", new DateTime(2024, 1, 1));

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.SqlServer;"));
            Assert.That(code, Does.Contain("var query = new QueryBreakdown(\n    selectClause: "));
            Assert.That(code, Does.Contain("query.HavingClause = \"SUM(o.Total) > 1000\";"));
            Assert.That(code, Does.Contain("query.AddParameter(\"@since\", new DateTime(2024, 1, 1));"));
            Assert.That(read.SelectClause.Clause, Is.EqualTo(query.SelectClause.Clause?.Trim()));
            Assert.That(read.FromClause.Clause, Is.EqualTo(query.FromClause.Clause?.Trim()));
            Assert.That(read.WhereClause.Clause, Is.EqualTo(query.WhereClause.Clause?.Trim()));
            Assert.That(read.GroupByClause.Clause, Is.EqualTo(query.GroupByClause.Clause?.Trim()));
            Assert.That(read.OrderByClause.Clause, Is.EqualTo(query.OrderByClause.Clause?.Trim()));
            Assert.That(read.Parameters["@since"], Is.EqualTo(new DateTime(2024, 1, 1)));
        });
    }

    [Test]
    public void Writes_QueryBreakdown_clauses_as_verbatim_strings_that_read_back()
    {
        // #192: @"…" with quotes doubled, not """ raw strings.
        var query = Query("SELECT c.Name FROM Customers c WHERE c.Path <> 'a\\b'");
        query.SelectClause.Clause = "c.Name,\n    o.Total AS \"Order Total\"";

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Not.Contain("\"\"\"\n"));
            Assert.That(code, Does.Contain("    selectClause: @\"\n        c.Name,\n            o.Total AS \"\"Order Total\"\"\""));
            Assert.That(code, Does.Contain("@\"c.Path <> 'a\\b'\""));
            Assert.That(read.SelectClause.Clause, Is.EqualTo("c.Name,\n    o.Total AS \"Order Total\""));
            Assert.That(read.WhereClause.Clause, Is.EqualTo("c.Path <> 'a\\b'"));
        });
    }

    private static IEnumerable<TestCaseData> TextOverLines()
    {
        TestCaseData Case(string dialect, Func<string, SqlServerQuery> parse, string where) =>
            new TestCaseData(parse, where).SetArgDisplayNames(dialect);

        yield return Case("SQL Server", SqlServerQuery.Parse, "a = 'x\n  y'");
        yield return Case("SQL Server, a quoted name", SqlServerQuery.Parse, "\"a\n  b\" = 1");
        yield return Case("PostgreSQL", SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse, "a = $$it's\n  y$$");
        yield return Case("Snowflake", sql => SqlTools.Breakdowns.Snowflake.QueryBreakdown.Parse(sql), "a = 'it\\'s\n  y'");
        yield return Case("Oracle", SqlTools.Breakdowns.Oracle.QueryBreakdown.Parse, "a = q'[x\n  y]'");
        yield return Case("MySQL", SqlTools.Breakdowns.MySql.QueryBreakdown.Parse, "a = \"it\\\"s\n  y\"");
        yield return Case("MariaDB", SqlTools.Breakdowns.MariaDb.QueryBreakdown.Parse, "a = 'it\\'s\n  y'");
        yield return Case("SQLite", SqlTools.Breakdowns.Sqlite.QueryBreakdown.Parse, "a = 'x\n  y'");
        yield return Case("BigQuery", SqlTools.Breakdowns.BigQuery.QueryBreakdown.Parse, "a = '''it's\n  y'''");
        yield return Case("Redshift", SqlTools.Breakdowns.Redshift.QueryBreakdown.Parse, "a = 'it\\'s\n  y'");
        yield return Case("SAP ASE", SqlTools.Breakdowns.SapAse.QueryBreakdown.Parse, "a = 'it''s\n  y'");
        yield return Case("SQL Anywhere", sql => SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown.Parse(sql), "a = 'it''s\n  y'");
    }

    [TestCaseSource(nameof(TextOverLines))]
    public void Text_over_lines_is_the_same_in_QueryBreakdown_code(Func<string, SqlServerQuery> parse, string where)
    {
        // #233: the lines inside a string are part of its value, so no indent is added to them or taken off.
        var code = parse($"SELECT id FROM t WHERE {where}").ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain($"    whereClause: @\"{where.Replace("\"", "\"\"")}\""));
            Assert.That(QueryBreakdownCode.Parse(code).WhereClause.Clause, Is.EqualTo(where));
        });
    }

    [Test]
    public void Text_over_lines_is_the_same_in_every_clause_of_QueryBreakdown_code()
    {
        const string text = "'x\n  y'";
        var query = new SqlServerQuery($"{text} AS a,\n    b", "t");
        query.GroupByClause.Clause = $"b, {text}";
        query.HavingClause.Clause = $"MAX(c) = {text}";
        query.OrderByClause.Clause = $"COALESCE(b, {text}) DESC";
        query.AddWithClause("r", $"SELECT {text} AS d");

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code.Split(text), Has.Length.EqualTo(6), code);
            Assert.That(read.SelectClause.Clause, Is.EqualTo(query.SelectClause.Clause));
            Assert.That(read.GroupByClause.Clause, Is.EqualTo(query.GroupByClause.Clause));
            Assert.That(read.HavingClause.Clause, Is.EqualTo(query.HavingClause.Clause));
            Assert.That(read.OrderByClause.Clause, Is.EqualTo(query.OrderByClause.Clause));
            Assert.That(read.GetSql(), Does.Contain(text));
        });
    }

    [Test]
    public void A_verbatim_string_on_a_new_line_keeps_text_over_lines_when_read()
    {
        var read = QueryBreakdownCode.Parse("var query = new QueryBreakdown(\"a\", \"t\", @\"\n        a = 'x\n        y'\");");

        Assert.That(read.WhereClause.Clause, Is.EqualTo("a = 'x\n        y'"));
    }

    [TestCase("a", "a")]
    [TestCase("a ASC, b desc", "a, b DESC")]
    [TestCase("COALESCE(a, b) DESC, 'x, y DESC'", "COALESCE(a, b) DESC, 'x, y DESC'")]
    [TestCase("[a, b]DESC, c", "[a, b] DESC, c")]
    [TestCase("a DESC NULLS LAST, b", "a DESC NULLS LAST, b")]
    [TestCase("description, t.desc_order", "description, t.desc_order")]
    [TestCase("CASE WHEN a = 1\n    THEN b END DESC", "CASE WHEN a = 1\n    THEN b END DESC")]
    public void Writes_order_by_as_a_line_for_each_column(string orderBy, string readBack)
    {
        // #237
        var query = new SqlTools.Breakdowns.SqlServer.QueryBreakdown("a", "t");
        query.OrderByClause.Clause = orderBy;

        var code = query.ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("query.OrderByClause.Add(").And.Not.Contain("OrderByClause = "));
            Assert.That(code.Contains("using SqlTools.SqlBreakdown.Enums.SQL;"), Is.EqualTo(code.Contains("SortDirection.Descending")));
            Assert.That(QueryBreakdownCode.Parse(code).OrderByClause.Clause!.ReplaceLineEndings("\n"), Is.EqualTo(readBack));
        });
    }

    [Test]
    public void Keeps_an_order_by_with_a_comment_as_text()
    {
        var query = new SqlTools.Breakdowns.SqlServer.QueryBreakdown("a", "t");
        query.OrderByClause.Clause = "a /* x, y */, b";

        Assert.That(query.ToQueryBreakdownCode(), Does.Contain("query.OrderByClause = \"a /* x, y */, b\";"));
    }

    [Test]
    public void Writes_a_MySQL_order_by_with_an_escaped_quote_whole()
    {
        var query = new SqlTools.Breakdowns.MySql.QueryBreakdown();
        query.SelectClause.Clause = "a";
        query.FromClause.Clause = "t";
        query.OrderByClause.Clause = @"IFNULL(a, 'it\'s, ') DESC, `b, c`";

        var code = query.ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain(", SortDirection.Descending);").And.Contain("query.OrderByClause.Add(\"`b, c`\");"));
            Assert.That(QueryBreakdownCode.Parse(code).OrderByClause.Clause, Is.EqualTo(query.OrderByClause.Clause));
        });
    }

    [Test]
    public void Writes_QueryBreakdown_offset_and_fetch_that_read_back()
    {
        // #190, #191: OFFSET and FETCH are clauses of their own in the C#, too.
        var query = Query("SELECT o.OrderId FROM Orders o ORDER BY o.OrderDate DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY");

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("query.OrderByClause.Add(\"o.OrderDate\", SortDirection.Descending);"));
            Assert.That(code, Does.Contain("query.OffsetClause = 20;"));
            Assert.That(code, Does.Contain("query.FetchClause = 10;"));
            Assert.That(read.OrderByClause.Clause, Is.EqualTo("o.OrderDate DESC"));
            Assert.That(read.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(read.FetchClause.Clause, Is.EqualTo("10"));
        });
    }

    [Test]
    public void QueryBreakdown_code_uses_the_dialects_namespace()
    {
        // #75: a PostgreSQL or Snowflake query names its own QueryBreakdown.
        var postgres = SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse("SELECT u.id FROM public.users u");
        var snowflake = SqlTools.Breakdowns.Snowflake.QueryBreakdown.Parse("SELECT ID FROM USERS", false);

        Assert.Multiple(() =>
        {
            Assert.That(postgres.ToQueryBreakdownCode(), Does.StartWith("using SqlTools.Breakdowns.PostgreSql;\n"));
            Assert.That(snowflake.ToQueryBreakdownCode(), Does.StartWith("using SqlTools.Breakdowns.Snowflake;\n"));
        });
    }

    [Test]
    public void An_Oracle_query_writes_its_namespace_bind_parameters_and_paging()
    {
        // #170: Oracle's QueryBreakdown names its own namespace, and its :name parameters are variables.
        var oracle = SqlTools.Breakdowns.Oracle.QueryBreakdown.Parse(
            "SELECT e.id, e.name FROM employees e WHERE e.dept_id = :dept ORDER BY e.name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY");
        oracle.AddParameter("dept", 20);

        var code = oracle.ToQueryBreakdownCode();
        var linq = oracle.ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.Oracle;\n"));
            Assert.That(code, Does.Contain("query.OrderByClause.Add(\"e.name\");"));
            Assert.That(code, Does.Contain("query.OffsetClause = 10;"));
            Assert.That(code, Does.Contain("query.FetchClause = 5;"));
            Assert.That(code, Does.Contain("query.AddParameter(\":dept\", 20);"));
            Assert.That(linq.Code, Does.Contain("var dept = 20;\n"));
            Assert.That(linq.Code, Does.Contain("e.dept_id == dept"));
            Assert.That(linq.Code, Does.EndWith("\n    .Skip(10)\n    .Take(5);"), linq.Code);
            Assert.That(linq.NotInLinq, Is.Empty, linq.Code);
        });
    }

    [Test]
    public void A_MySQL_query_names_its_positional_parameters_in_LINQ()
    {
        // #178: a ? has no name, and they share one key in Parameters, so LINQ names each in order.
        var mySql = SqlTools.Breakdowns.MySql.QueryBreakdown.Parse(
            "SELECT e.id FROM `employees` e WHERE e.dept_id = ? AND e.name = @name AND e.note = \"it\\'s\" AND e.code <> ? ORDER BY e.name LIMIT ?, ?");
        mySql.AddParameter("name", "Ann");

        var linq = mySql.ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(linq.Code, Does.Contain("string p1 = default; // @p1: give it its value.\n"));
            Assert.That(linq.Code, Does.Contain("var name = \"Ann\";\n"));
            Assert.That(linq.Code, Does.Contain("int skip = default;"));
            Assert.That(linq.Code, Does.Contain("int take = default;"));
            Assert.That(linq.Code, Does.Contain("e.dept_id == p1 && e.name == name && e.note == \"it's\" && e.code != p2"));
            Assert.That(linq.Code, Does.EndWith("\n    .Skip(skip)\n    .Take(take);"), linq.Code);
            Assert.That(linq.Code, Does.Not.Contain("?"), linq.Code);
            Assert.That(linq.NotInLinq, Is.Empty, linq.Code);
        });
    }

    [Test]
    public void A_MySQL_query_writes_QueryBreakdown_code_that_reads_back()
    {
        var mySql = SqlTools.Breakdowns.MySql.QueryBreakdown.Parse(
            "SELECT e.id FROM employees e WHERE e.dept_id = ? AND e.name = @name AND e.note = \"it\\'s\" LIMIT ?, ?");
        mySql.AddParameter("name", "Ann");

        var code = mySql.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.MySql;\n"));
            Assert.That(code, Does.Contain("query.OffsetClause = \"?\";"));
            Assert.That(code, Does.Contain("query.FetchClause = \"?\";"));
            Assert.That(code, Does.Contain("query.AddParameter(\"@name\", \"Ann\");"));
            Assert.That(code, Does.Contain("// Each ? takes its value, in order, when the SQL runs."));
            Assert.That(code, Does.Not.Contain("AddParameter(\"?\""));
            Assert.That(code, Does.Contain("query.IsOffsetFirst = true;"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.MySql.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(mySql.GetSql())), code);
        });
    }

    // #251: each ? takes its value in the order it's written, so the offset has to stay first only where it was.
    [TestCase("SELECT id FROM t LIMIT ?, ?", "LIMIT ?, ?")]
    [TestCase("SELECT id FROM t LIMIT ? OFFSET ?", "LIMIT ? OFFSET ?")]
    [TestCase("SELECT id FROM t ORDER BY id LIMIT 20, 10", "LIMIT 10 OFFSET 20")]
    public void A_MySQL_LIMIT_keeps_its_order_in_QueryBreakdown_code(string sql, string limit)
    {
        var code = SqlTools.Breakdowns.MySql.QueryBreakdown.Parse(sql).ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(code.Contains("IsOffsetFirst", StringComparison.Ordinal), Is.EqualTo(limit == "LIMIT ?, ?"), code);
            Assert.That(OneLine(QueryBreakdownCode.Parse(code).GetSql()), Does.EndWith(limit), code);
        });
    }

    [Test]
    public void IsOffsetFirst_is_read_only_for_MySQL_and_MariaDB()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\nquery.IsOffsetFirst = true;";

        Assert.Multiple(() =>
        {
            Assert.That(() => QueryBreakdownCode.Parse(code), Throws.TypeOf<CSharpQueryException>());
            Assert.That(() => QueryBreakdownCode.Parse($"using SqlTools.Breakdowns.MySql;\n{code}"), Throws.Nothing);
            Assert.That(() => QueryBreakdownCode.Parse($"using SqlTools.Breakdowns.MariaDb;\n{code}"), Throws.Nothing);
        });
    }

    [Test]
    public void A_MySQL_CTE_is_written_with_its_own_strings_and_parameters()
    {
        var mySql = SqlTools.Breakdowns.MySql.QueryBreakdown.Parse(
            "WITH r AS (SELECT id FROM t WHERE x = 'it\\'s' AND y = ?) SELECT r.id FROM r WHERE r.id > ?");

        var linq = mySql.ToLinq(LinqSyntax.Method).Code;

        Assert.Multiple(() =>
        {
            Assert.That(mySql.ToQueryBreakdownCode(), Does.Contain("query.AddWithClause(\"r\", @\"SELECT id FROM t WHERE x = 'it\\'s' AND y = ?\");"));
            Assert.That(linq, Does.Contain("t.x == \"it's\" && t.y == p1"), linq);
            Assert.That(linq, Does.Contain("r.id > p2"), linq);
        });
    }

    [Test]
    public void A_CTE_added_to_a_MySQL_query_and_names_already_used_are_left_free()
    {
        var mySql = new SqlTools.Breakdowns.MySql.QueryBreakdown("r.id", "r", "r.p1 = ? AND r.skip = 1");
        mySql.OffsetClause.Clause = "?";
        mySql.AddWithClause("r", "SELECT id FROM t WHERE y = ?");

        var linq = mySql.ToLinq(LinqSyntax.Method).Code;

        Assert.Multiple(() =>
        {
            Assert.That(linq, Does.Contain("t.y == p2"), linq);
            Assert.That(linq, Does.Contain("r.p1 == p3"), linq);
            Assert.That(linq, Does.Contain(".Skip(skipValue)"), linq);
        });
    }

    [Test]
    public void A_MySQL_query_writes_its_entities()
    {
        var mySql = SqlTools.Breakdowns.MySql.QueryBreakdown.Parse("SELECT e.id FROM `employees` e WHERE e.name = \"Ann\" AND e.boss = ?");

        Assert.Multiple(() =>
        {
            Assert.That(mySql.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(mySql.ToEntityCode(), Does.Contain("compared to 'Ann'"));
            Assert.That(mySql.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    private static SqlTools.Breakdowns.MariaDb.QueryBreakdown MariaDb(string sql) => SqlTools.Breakdowns.MariaDb.QueryBreakdown.Parse(sql);

    [Test]
    public void A_MariaDB_query_is_written_as_LINQ()
    {
        // #179: read as MySQL's, with OFFSET … FETCH.
        var linq = MariaDb(
            "SELECT e.id FROM `employees` e WHERE e.dept_id = ? AND e.note = \"it\\'s\" ORDER BY e.name OFFSET ? ROWS FETCH NEXT ? ROWS ONLY").ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(linq.Code, Does.Contain("e.dept_id == p1 && e.note == \"it's\""), linq.Code);
            Assert.That(linq.Code, Does.EndWith("\n    .Skip(skip)\n    .Take(take);"), linq.Code);
            Assert.That(linq.NotInLinq, Is.Empty, linq.Code);
        });
    }

    [Test]
    public void What_LINQ_lacks_of_MariaDBs_own_clauses_is_noted()
    {
        var ties = MariaDb("SELECT e.id FROM employees e ORDER BY e.id FETCH FIRST 5 ROWS WITH TIES FOR UPDATE SKIP LOCKED").ToLinq();
        var examined = MariaDb("SELECT e.id FROM employees e WHERE e.id > 1 UNION SELECT b.id FROM b LIMIT 5 ROWS EXAMINED 100").ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(ties.NotInLinq, Is.EqualTo(new[]
            {
                "FETCH FIRST 5 ROWS WITH TIES (LINQ's Take counts rows)",
                "FOR UPDATE SKIP LOCKED (LINQ can't lock rows)",
            }));
            Assert.That(ties.Code, Does.Contain("// Not in LINQ: FOR UPDATE SKIP LOCKED (LINQ can't lock rows)\n"));
            Assert.That(ties.Code, Does.Not.Contain("Take(5)"));
            Assert.That(examined.NotInLinq, Has.Some.StartsWith("ROWS EXAMINED 100"));
            Assert.That(examined.NotInLinq, Has.Some.Contains("UNION SELECT b.id FROM b (it has UNION, EXCEPT or INTERSECT)"));
        });
    }

    [TestCase("SELECT id FROM a INTERSECT SELECT id FROM b ORDER BY id OFFSET 10 ROWS FETCH FIRST 5 ROWS WITH TIES FOR UPDATE WAIT 3")]
    [TestCase("SELECT id FROM a WHERE x = ? LIMIT ?, ? ROWS EXAMINED 100")]
    [TestCase("WITH r AS (SELECT id FROM t WHERE y = 1) SELECT id FROM r FETCH FIRST 5 ROWS ONLY")]
    public void A_MariaDB_query_writes_QueryBreakdown_code_that_reads_back(string sql)
    {
        var query = MariaDb(sql);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.MariaDb;\n"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.MariaDb.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(query.GetSql())), code);
        });
    }

    // The SQL on one line, without the spaces inside brackets: a CTE added in code goes on lines of its own.
    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        .Replace("( ", "(", StringComparison.Ordinal).Replace(" )", ")", StringComparison.Ordinal);

    [Test]
    public void MariaDBs_own_clauses_are_read_only_for_MariaDB()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\n";
        const string mariaDb = "using SqlTools.Breakdowns.MariaDb;\n" + code;

        Assert.Multiple(() =>
        {
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.LockClause = \"FOR UPDATE\";"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.IsWithTies = true;"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(() => QueryBreakdownCode.Parse(mariaDb + "query.IsWithTies = 1;"), Throws.TypeOf<CSharpQueryException>().With.Message.Contains("IsWithTies should be true or false."));
            Assert.That(QueryBreakdownCode.Parse(mariaDb + "query.LockClause.Clause = \"FOR UPDATE\";").GetSql(), Does.Contain("FOR UPDATE"));
        });
    }

    [Test]
    public void A_MariaDB_query_writes_its_entities()
    {
        var mariaDb = MariaDb("SELECT e.id FROM `employees` e WHERE e.name = \"Ann\" FOR UPDATE");

        Assert.Multiple(() =>
        {
            Assert.That(mariaDb.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(mariaDb.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    [Test]
    public void A_SQLite_query_names_its_positional_parameters_in_LINQ()
    {
        // #180: a ? has no name, ?1 can be used twice, and CURRENT_TIMESTAMP is UTC.
        var sqlite = SqlTools.Breakdowns.Sqlite.QueryBreakdown.Parse(
            "SELECT e.id FROM [employees] e WHERE e.dept_id == ?1 AND e.name = $name AND e.boss <> ?1 AND e.code = ? AND e.hired < CURRENT_TIMESTAMP ORDER BY e.name LIMIT ?, ?");
        sqlite.AddParameter("?1", 7);

        var linq = sqlite.ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(linq.Code, Does.Contain("var p1 = 7;\n"), linq.Code);
            Assert.That(linq.Code, Does.Contain("e.dept_id == p1 && e.name == name && e.boss != p1 && e.code == p3"), linq.Code);
            Assert.That(linq.Code, Does.Contain("e.hired < DateTime.UtcNow"), linq.Code);
            Assert.That(linq.Code, Does.EndWith("\n    .Skip(skip)\n    .Take(take);"), linq.Code);
            Assert.That(linq.NotInLinq, Is.Empty, linq.Code);
        });
    }

    [Test]
    public void A_SQLite_query_writes_code_that_reads_back_and_its_entities()
    {
        var sqlite = SqlTools.Breakdowns.Sqlite.QueryBreakdown.Parse(
            "WITH r AS (SELECT t.id FROM t WHERE t.y = ?) SELECT e.id FROM `employees` e WHERE e.id > ? AND e.name = 'Ann' LIMIT ?");

        var code = sqlite.ToQueryBreakdownCode();
        var linq = sqlite.ToLinq(LinqSyntax.Method).Code;

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.Sqlite;\n"));
            Assert.That(QueryBreakdownCode.Parse(code).WhereClause.Clause, Is.EqualTo(sqlite.WhereClause.Clause));
            Assert.That(linq, Does.Contain("t.y == p1"), linq);
            Assert.That(linq, Does.Contain("e.id > p2"), linq);
            Assert.That(sqlite.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(sqlite.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    private static SqlTools.Breakdowns.BigQuery.QueryBreakdown BigQuery(string sql) => SqlTools.Breakdowns.BigQuery.QueryBreakdown.Parse(sql);

    [Test]
    public void A_BigQuery_query_names_its_positional_parameters_in_LINQ()
    {
        // #181: its strings, backticks and ? are read as plain SQL first.
        var linq = BigQuery(
            "SELECT e.id FROM `employees` e WHERE e.dept_id = ? AND e.note = \"it\\'s\" AND e.code <> ? ORDER BY e.name LIMIT ? OFFSET ?").ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(linq.Code, Does.Contain("e.dept_id == p1 && e.note == \"it's\" && e.code != p2"), linq.Code);
            Assert.That(linq.Code, Does.Contain("int skip = default;"), linq.Code);
            Assert.That(linq.Code, Does.Contain("int take = default;"), linq.Code);
            Assert.That(linq.Code, Does.EndWith("\n    .Skip(skip)\n    .Take(take);"), linq.Code);
            Assert.That(linq.Code, Does.Not.Contain("?"), linq.Code);
            Assert.That(linq.NotInLinq, Is.Empty, linq.Code);
        });
    }

    [Test]
    public void What_LINQ_lacks_of_BigQuerys_own_clauses_is_noted()
    {
        var windows = BigQuery("SELECT e.id FROM employees e WHERE e.id > 1 QUALIFY ROW_NUMBER() OVER w = 1 WINDOW w AS (PARTITION BY e.dept ORDER BY e.id)").ToLinq();
        var union = BigQuery("SELECT e.id FROM employees e WHERE e.id > 1 UNION ALL SELECT b.id FROM b").ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(windows.NotInLinq, Has.Some.EqualTo("QUALIFY ROW_NUMBER() OVER w = 1 (LINQ has no window functions)"));
            Assert.That(windows.NotInLinq, Has.Some.EqualTo("WINDOW w AS (PARTITION BY e.dept ORDER BY e.id) (LINQ has no window functions)"));
            Assert.That(windows.Code, Does.Contain("// Not in LINQ: QUALIFY ROW_NUMBER() OVER w = 1 (LINQ has no window functions)\n"));
            Assert.That(union.NotInLinq, Has.Some.Contains("UNION ALL SELECT b.id FROM b (it has UNION, EXCEPT or INTERSECT)"));
        });
    }

    [TestCase("SELECT team, RANK() OVER w AS r FROM players WHERE score > ? QUALIFY r = 1 WINDOW w AS (PARTITION BY team ORDER BY score DESC) ORDER BY team LIMIT 5 OFFSET 10")]
    [TestCase("SELECT id FROM a WHERE x = ? INTERSECT DISTINCT SELECT id FROM b ORDER BY id LIMIT 5")]
    [TestCase("WITH r AS (SELECT id FROM t WHERE y = 1) SELECT id FROM r LIMIT 5")]
    public void A_BigQuery_query_writes_QueryBreakdown_code_that_reads_back(string sql)
    {
        var query = BigQuery(sql);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.BigQuery;\n"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.BigQuery.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(query.GetSql())), code);
        });
    }

    [Test]
    public void BigQuerys_own_clauses_are_read_only_for_BigQuery()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\n";
        const string bigQuery = "using SqlTools.Breakdowns.BigQuery;\n" + code;
        var written = BigQuery("SELECT a FROM t QUALIFY RANK() OVER (ORDER BY a) = 1").ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("query.QualifyClause = \"RANK() OVER (ORDER BY a) = 1\";"));
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.QualifyClause = \"x = 1\";"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(QueryBreakdownCode.Parse(bigQuery + "query.QualifyClause = \"x = 1\";").GetSql(), Does.Contain("QUALIFY"));
        });
    }

    [Test]
    public void A_BigQuery_query_writes_its_entities()
    {
        var bigQuery = BigQuery("SELECT e.id FROM `employees` e WHERE e.name = \"Ann\"");

        Assert.Multiple(() =>
        {
            Assert.That(bigQuery.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(bigQuery.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    private static SqlTools.Breakdowns.Redshift.QueryBreakdown Redshift(string sql) => SqlTools.Breakdowns.Redshift.QueryBreakdown.Parse(sql);

    [Test]
    public void A_Redshift_query_is_LINQ_as_PostgreSQLs_is_with_TOP_as_Take()
    {
        // #182: TOP n is its row count, as LIMIT n is, and its strings' backslash escapes are read first.
        var top = Redshift("SELECT TOP 10 e.id FROM employees e WHERE e.note = 'it\\'s' AND e.dept_id = $1 ORDER BY e.name").ToLinq(LinqSyntax.Method);
        var page = Redshift("SELECT u.id FROM public.users u WHERE u.status = 'active' ORDER BY u.created_at DESC LIMIT 10 OFFSET 20").ToLinq(LinqSyntax.Method);
        var postgres = SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse(
            "SELECT u.id FROM public.users u WHERE u.status = 'active' ORDER BY u.created_at DESC LIMIT 10 OFFSET 20").ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(top.Code, Does.Contain("e.note == \"it's\""), top.Code);
            Assert.That(top.Code, Does.EndWith("\n    .Take(10);"), top.Code);
            Assert.That(top.NotInLinq, Is.Empty, top.Code);
            Assert.That(page.Code, Is.EqualTo(postgres.Code));
            Assert.That(page.NotInLinq, Is.Empty, page.Code);
        });
    }

    [Test]
    public void What_LINQ_lacks_of_a_Redshift_query_is_noted()
    {
        var union = Redshift("SELECT e.id FROM employees e WHERE e.id > 1 UNION ALL SELECT b.id FROM b").ToLinq();

        Assert.That(union.NotInLinq, Has.Some.Contains("UNION ALL SELECT b.id FROM b (it has UNION, EXCEPT or INTERSECT)"));
    }

    [TestCase("SELECT TOP 5 team, score FROM players WHERE score > $1 ORDER BY score DESC")]
    [TestCase("SELECT id FROM a WHERE x = 'it\\'s' UNION SELECT id FROM b ORDER BY id LIMIT 5 OFFSET 10")]
    [TestCase("WITH r AS (SELECT id FROM t WHERE y = 'a\\'b') SELECT id FROM r LIMIT 5")]
    public void A_Redshift_query_writes_QueryBreakdown_code_that_reads_back(string sql)
    {
        var query = Redshift(sql);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.Redshift;\n"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.Redshift.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(query.GetSql())), code);
        });
    }

    [Test]
    public void Redshifts_TOP_is_written_and_read_only_for_Redshift()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\nquery.FetchClause = 5;\n";
        var written = Redshift("SELECT TOP 5 a FROM t").ToQueryBreakdownCode();
        var limit = Redshift("SELECT a FROM t LIMIT 5").ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("query.IsTopPaging = true;"));
            Assert.That(limit, Does.Not.Contain("IsTopPaging"));
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.IsTopPaging = true;"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(OneLine(QueryBreakdownCode.Parse("using SqlTools.Breakdowns.Redshift;\n" + code + "query.IsTopPaging = true;").GetSql()),
                Is.EqualTo("SELECT TOP 5 a FROM t"));
        });
    }

    [Test]
    public void A_Redshift_query_writes_its_entities()
    {
        var redshift = Redshift("SELECT e.id FROM employees e WHERE e.name = 'Ann'");

        Assert.Multiple(() =>
        {
            Assert.That(redshift.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(redshift.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    private static SqlTools.Breakdowns.SapAse.QueryBreakdown SapAse(string sql) => SqlTools.Breakdowns.SapAse.QueryBreakdown.Parse(sql);

    [Test]
    public void A_SAP_ASE_query_is_LINQ_as_SQL_Servers_is_with_TOP_as_Take()
    {
        // #183: TOP n is its row count, and ROWS LIMIT n OFFSET m its row count and offset.
        var top = SapAse("SELECT TOP 10 e.id FROM employees e WHERE e.dept_id = @dept ORDER BY e.name").ToLinq(LinqSyntax.Method);
        var page = SapAse("SELECT u.id FROM users u WHERE u.status = 'active' ORDER BY u.created_at DESC ROWS LIMIT 10 OFFSET 20").ToLinq(LinqSyntax.Method);
        var sqlServer = SqlServerQuery.Parse(
            "SELECT u.id FROM users u WHERE u.status = 'active' ORDER BY u.created_at DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY").ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(top.Code, Does.Contain("e.dept_id == dept"), top.Code);
            Assert.That(top.Code, Does.EndWith("\n    .Take(10);"), top.Code);
            Assert.That(top.NotInLinq, Is.Empty, top.Code);
            Assert.That(page.Code, Is.EqualTo(sqlServer.Code));
            Assert.That(page.NotInLinq, Is.Empty, page.Code);
        });
    }

    [Test]
    public void What_LINQ_lacks_of_a_SAP_ASE_query_is_noted()
    {
        var compute = SapAse("SELECT region, amount FROM sales ORDER BY region COMPUTE SUM(amount) BY region").ToLinq();
        var options = SapAse("SELECT id FROM orders WHERE id > 5 AT ISOLATION READ UNCOMMITTED").ToLinq();
        var outer = SapAse("SELECT c.name, o.total FROM customers c, orders o WHERE c.id *= o.customer_id").ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(compute.NotInLinq, Has.Some.StartsWith("COMPUTE SUM(amount) BY region (LINQ has no summary rows"), compute.Code);
            Assert.That(options.NotInLinq, Has.Some.StartsWith("AT ISOLATION READ UNCOMMITTED (LINQ can't lock rows"), options.Code);
            Assert.That(outer.NotInLinq, Has.Some.Contains("SAP ASE's old outer join, *= or =*"), outer.Code);
        });
    }

    [TestCase("SELECT TOP 5 team, score FROM players WHERE score > @min ORDER BY score DESC")]
    [TestCase("SELECT id FROM orders WHERE note = 'it''s' ORDER BY id ROWS LIMIT 5 OFFSET 10")]
    [TestCase("SELECT id FROM orders ROWS LIMIT 5")]
    [TestCase("SELECT region, amount FROM sales ORDER BY region COMPUTE SUM(amount) BY region")]
    [TestCase("SELECT id FROM a WHERE x = 1 UNION SELECT id FROM b")]
    [TestCase("SELECT id FROM orders WHERE id > 5 AT ISOLATION READ UNCOMMITTED")]
    public void A_SAP_ASE_query_writes_QueryBreakdown_code_that_reads_back(string sql)
    {
        var query = SapAse(sql);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.SapAse;\n"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.SapAse.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(query.GetSql())), code);
        });
    }

    [Test]
    public void SAP_ASEs_ROWS_LIMIT_is_written_and_read_only_for_SAP_ASE()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\nquery.FetchClause = 5;\n";
        var written = SapAse("SELECT a FROM t ROWS LIMIT 5").ToQueryBreakdownCode();
        var top = SapAse("SELECT TOP 5 a FROM t").ToQueryBreakdownCode();
        var compute = SapAse("SELECT a FROM t COMPUTE COUNT(a)").ToQueryBreakdownCode();

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("query.IsRowsLimitPaging = true;"));
            Assert.That(top, Does.Not.Contain("IsRowsLimitPaging"));
            Assert.That(compute, Does.Contain("query.ComputeClause = ").And.Contain("COMPUTE COUNT(a)"));
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.IsRowsLimitPaging = true;"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.ComputeClause = \"COMPUTE COUNT(a)\";"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(OneLine(QueryBreakdownCode.Parse("using SqlTools.Breakdowns.SapAse;\n" + code).GetSql()), Is.EqualTo("SELECT TOP 5 a FROM t"));
            Assert.That(OneLine(QueryBreakdownCode.Parse("using SqlTools.Breakdowns.SapAse;\n" + code + "query.IsRowsLimitPaging = true;").GetSql()),
                Is.EqualTo("SELECT a FROM t ROWS LIMIT 5"));
        });
    }

    [Test]
    public void A_SAP_ASE_query_writes_its_entities()
    {
        var ase = SapAse("SELECT e.id FROM employees e WHERE e.name = 'Ann'");

        Assert.Multiple(() =>
        {
            Assert.That(ase.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(ase.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    private static SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown SqlAnywhere(string sql, SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax syntax = default) =>
        SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown.Parse(sql, syntax);

    [Test]
    public void A_SQL_Anywhere_query_is_LINQ_as_SQL_Servers_is_with_TOP_START_AT_as_Skip_and_Take()
    {
        // #184: TOP n START AT m, FIRST and LIMIT are its row count and offset, and :name and ? its parameters.
        var top = SqlAnywhere("SELECT TOP 10 e.id FROM employees e WHERE e.dept_id = :dept ORDER BY e.name").ToLinq(LinqSyntax.Method);
        var page = SqlAnywhere("SELECT TOP 10 START AT 21 u.id FROM users u WHERE u.status = 'active' ORDER BY u.created_at DESC").ToLinq(LinqSyntax.Method);
        var limit = SqlAnywhere("SELECT u.id FROM users u WHERE u.status = 'active' ORDER BY u.created_at DESC LIMIT 10 OFFSET 20").ToLinq(LinqSyntax.Method);
        var first = SqlAnywhere("SELECT FIRST e.id FROM employees e ORDER BY e.name").ToLinq(LinqSyntax.Method);
        var placeholders = SqlAnywhere("SELECT e.id FROM employees e WHERE e.dept_id = ? AND e.grade > ?").ToLinq(LinqSyntax.Method);
        var transactSql = SqlAnywhere("SELECT e.id FROM employees e WHERE e.dept_id = @dept", SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax.TransactSql).ToLinq(LinqSyntax.Method);
        var sqlServer = SqlServerQuery.Parse(
            "SELECT u.id FROM users u WHERE u.status = 'active' ORDER BY u.created_at DESC OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY").ToLinq(LinqSyntax.Method);

        Assert.Multiple(() =>
        {
            Assert.That(top.Code, Does.Contain("e.dept_id == dept"), top.Code);
            Assert.That(top.Code, Does.EndWith("\n    .Take(10);"), top.Code);
            Assert.That(top.NotInLinq, Is.Empty, top.Code);
            Assert.That(page.Code, Is.EqualTo(sqlServer.Code));
            Assert.That(limit.Code, Is.EqualTo(sqlServer.Code));
            Assert.That(first.Code, Does.EndWith("\n    .Take(1);"), first.Code);
            Assert.That(placeholders.Code, Does.Contain("e.dept_id == p1").And.Contain("e.grade > p2"), placeholders.Code);
            Assert.That(transactSql.Code, Does.Contain("e.dept_id == dept"), transactSql.Code);
        });
    }

    [Test]
    public void What_LINQ_lacks_of_a_SQL_Anywhere_query_is_noted()
    {
        var options = SqlAnywhere("SELECT id FROM orders WHERE id > 5 ORDER BY id FOR READ ONLY").ToLinq();
        var key = SqlAnywhere("SELECT c.name, o.total FROM customers c KEY JOIN orders o").ToLinq();

        Assert.Multiple(() =>
        {
            Assert.That(options.NotInLinq, Has.Some.StartsWith("FOR READ ONLY (LINQ can't lock rows"), options.Code);
            Assert.That(key.NotInLinq, Has.Some.StartsWith("KEY JOIN (SQL Anywhere joins on the foreign key"), key.Code);
        });
    }

    [TestCase("SELECT TOP 5 team, score FROM players WHERE score > :min ORDER BY score DESC")]
    [TestCase("SELECT TOP 5 START AT 11 id FROM orders WHERE note = 'it''s' ORDER BY id")]
    [TestCase("SELECT FIRST id FROM orders ORDER BY id")]
    [TestCase("SELECT id FROM orders ORDER BY id LIMIT 5 OFFSET 10")]
    [TestCase("SELECT id FROM a WHERE x = 1 UNION SELECT id FROM b")]
    [TestCase("SELECT id FROM orders WHERE id > 5 FOR UPDATE")]
    public void A_SQL_Anywhere_query_writes_QueryBreakdown_code_that_reads_back(string sql)
    {
        var query = SqlAnywhere(sql);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.StartWith("using SqlTools.Breakdowns.SqlAnywhere;\n"));
            Assert.That(read, Is.TypeOf<SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown>());
            Assert.That(OneLine(read.GetSql()), Is.EqualTo(OneLine(query.GetSql())), code);
        });
    }

    [Test]
    public void SQL_Anywheres_syntax_and_row_limit_are_written_and_read_only_for_SQL_Anywhere()
    {
        const string code = "var query = new QueryBreakdown(\"a\", \"t\");\nquery.FetchClause = 5;\n";
        const string usings = "using SqlTools.Breakdowns.SqlAnywhere;\n";
        var limit = SqlAnywhere("SELECT a FROM t LIMIT 5").ToQueryBreakdownCode();
        var transactSql = SqlAnywhere("SELECT a FROM t WHERE b = @b", SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax.TransactSql);
        transactSql.AddParameter("@b", 3);
        var top = SqlAnywhere("SELECT TOP 5 a FROM t").ToQueryBreakdownCode();
        var read = (SqlTools.Breakdowns.SqlAnywhere.QueryBreakdown)QueryBreakdownCode.Parse(transactSql.ToQueryBreakdownCode());

        Assert.Multiple(() =>
        {
            Assert.That(limit, Does.Contain("query.RowLimit = SqlAnywhereRowLimit.Limit;"));
            Assert.That(transactSql.ToQueryBreakdownCode(), Does.Contain("query.Syntax = SqlAnywhereSyntax.TransactSql;"));
            Assert.That(top, Does.Not.Contain("RowLimit").And.Not.Contain("Syntax"));
            Assert.That(read.Syntax, Is.EqualTo(SqlTools.Breakdowns.SqlAnywhere.SqlAnywhereSyntax.TransactSql));
            Assert.That(read.Parameters.Keys, Is.EqualTo(new[] { "@b" }));
            Assert.That(() => QueryBreakdownCode.Parse(code + "query.RowLimit = SqlAnywhereRowLimit.Limit;"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(() => QueryBreakdownCode.Parse(usings + code + "query.RowLimit = SqlAnywhereRowLimit.Most;"),
                Throws.TypeOf<CSharpQueryException>().With.Message.Contains("SqlAnywhereRowLimit.Top, SqlAnywhereRowLimit.First, SqlAnywhereRowLimit.Limit"));
            Assert.That(() => QueryBreakdownCode.Parse(usings + code + "query.Syntax = 1;"), Throws.TypeOf<CSharpQueryException>());
            Assert.That(OneLine(QueryBreakdownCode.Parse(usings + code).GetSql()), Is.EqualTo("SELECT TOP 5 a FROM t"));
            Assert.That(OneLine(QueryBreakdownCode.Parse(usings + code + "query.RowLimit = SqlAnywhereRowLimit.Limit;").GetSql()),
                Is.EqualTo("SELECT a FROM t LIMIT 5"));
        });
    }

    [Test]
    public void A_SQL_Anywhere_query_writes_its_entities()
    {
        var sqlAnywhere = SqlAnywhere("SELECT e.id FROM employees e WHERE e.name = 'Ann'");

        Assert.Multiple(() =>
        {
            Assert.That(sqlAnywhere.ToEntityCode(), Does.Contain("public partial class Employee\n"));
            Assert.That(sqlAnywhere.ToDbContextCode(), Does.Contain("employees"));
        });
    }

    [Test]
    public void QueryBreakdown_code_adds_a_CTE_that_reads_back()
    {
        var query = Query("""
            WITH Recent AS (SELECT o.CustomerId FROM Orders o WHERE o.Total > 100)
            SELECT r.CustomerId FROM Recent r
            """);

        var code = query.ToQueryBreakdownCode();
        var read = QueryBreakdownCode.Parse(code);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("query.AddWithClause(\"Recent\", "));
            Assert.That(read.WithClauses.Select(w => w.TableName), Is.EqualTo(new[] { "Recent" }));
        });
    }

    [Test]
    public void Null_is_refused()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => QueryCSharp.ToLinq(null!));
            Assert.Throws<ArgumentNullException>(() => QueryCSharp.ToQueryBreakdownCode(null!));
        });
    }
}
