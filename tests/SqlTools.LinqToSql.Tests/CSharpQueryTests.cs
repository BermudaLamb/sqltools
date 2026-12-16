using SqlTools.Breakdowns.LinqToSql;

namespace SqlTools.LinqToSql.Tests;

/// <summary>
/// LINQ and QueryBreakdown code read from C# text, never compiled or run (#65).
/// </summary>
[TestFixture]
public class CSharpQueryTests
{
    private static readonly string NL = Environment.NewLine;

    private const string QuerySyntax = """
        // Orders per customer since a date, in LINQ query syntax.
        var since = new DateTime(2024, 1, 1);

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
                OrderCount = g.Count(),
                Revenue = g.Sum(o => o.Total),
            };
        """;

    private const string MethodSyntax = """
        var since = new DateTime(2024, 1, 1);
        var query = db.Customers
            .Join(db.Orders, c => c.CustomerId, o => o.CustomerId, (c, o) => new { c, o })
            .Where(x => x.o.OrderDate >= since)
            .GroupBy(x => new { x.c.CustomerId, x.c.Name })
            .Where(g => g.Sum(x => x.o.Total) > 1000)
            .OrderByDescending(g => g.Sum(x => x.o.Total))
            .Select(g => new { g.Key.CustomerId, g.Key.Name, OrderCount = g.Count(), Revenue = g.Sum(x => x.o.Total) });
        """;

    private static string Lines(params string[] lines) => string.Join(NL, lines);

    private static CSharpQueryException Refused(string csharp) =>
        Assert.Throws<CSharpQueryException>(() => LinqQueryBreakdown.Parse(csharp))!;

    [TestCase(QuerySyntax, false)]
    [TestCase(MethodSyntax, true)]
    public void Reads_a_join_group_and_having_in_either_syntax(string csharp, bool methodSyntax)
    {
        var query = LinqQueryBreakdown.Parse(csharp);

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(Lines("c.CustomerId,", "c.Name,", "COUNT(*) AS OrderCount,", "SUM(o.Total) AS Revenue")));
            Assert.That(query.FromClause.Clause, Is.EqualTo(Lines("Customers c", "INNER JOIN Orders o ON c.CustomerId = o.CustomerId")));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("o.OrderDate >= @since"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("c.CustomerId, c.Name"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("SUM(o.Total) > 1000"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("SUM(o.Total) DESC"));
            Assert.That(query.Parameters["@since"], Is.EqualTo(new DateTime(2024, 1, 1)));
            Assert.That(query.IsMethodSyntax, Is.EqualTo(methodSyntax));
        });
    }

    [TestCase("from c in db.Customers from o in c.Orders from s in o.Shipments select s.ShippedOn", TestName = "In query syntax")]
    [TestCase("db.Customers.SelectMany(c => c.Orders, (c, o) => new { c, o }).SelectMany(x => x.o.Shipments, (x, s) => s.ShippedOn)", TestName = "In method syntax")]
    public void Reads_navigations_as_joins_on_the_conventional_key(string csharp)
    {
        var query = LinqQueryBreakdown.Parse(csharp);

        Assert.That(query.FromClause.Clause, Is.EqualTo(Lines(
            "Customers c",
            "INNER JOIN Orders o ON c.CustomerId = o.CustomerId",
            "INNER JOIN Shipments s ON o.OrderId = s.OrderId")));
    }

    [Test]
    public void Reads_DefaultIfEmpty_on_a_navigation_as_a_left_join()
    {
        var query = LinqQueryBreakdown.Parse("from c in db.Customers from o in c.Orders.DefaultIfEmpty() select new { c.Name, o.Total }");

        Assert.That(query.FromClause.Clause, Is.EqualTo(Lines("Customers c", "LEFT JOIN Orders o ON c.CustomerId = o.CustomerId")));
    }

    [Test]
    public void Refuses_SelectMany_over_anything_but_a_navigation()
    {
        Assert.That(Refused("db.Customers.SelectMany(c => db.Orders, (c, o) => o)").Message, Does.Contain("SelectMany can be read over a navigation"));
    }

    [Test]
    public void Writes_the_sql()
    {
        var sql = LinqQueryBreakdown.Parse(QuerySyntax).ToSqlServerSql();

        Assert.That(sql, Does.Contain("INNER JOIN Orders o ON c.CustomerId = o.CustomerId").And.Contain("HAVING").And.Contain("SUM(o.Total) > 1000"));
    }

    [Test]
    public void Reads_filters_ordering_and_a_projection()
    {
        var query = LinqQueryBreakdown.Parse(
            "db.Customers.Where(c => c.IsActive == true && c.Country == \"UK\").OrderBy(c => c.Name).ThenByDescending(c => c.City).Select(c => new { c.Name, Town = c.City })");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo(Lines("c.Name,", "c.City AS Town")));
            Assert.That(query.FromClause.Clause, Is.EqualTo("Customers c"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("c.IsActive = 1 AND c.Country = 'UK'"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("c.Name, c.City DESC"));
        });
    }

    [Test]
    public void Selects_everything_when_there_is_no_select()
    {
        var query = LinqQueryBreakdown.Parse("context.Customers.Where(c => c.Name != null)");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("*"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("c.Name IS NOT NULL"));
        });
    }

    [Test]
    public void Reads_take_skip_count_and_distinct()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LinqQueryBreakdown.Parse("db.Orders.Take(5)").SelectClause.Clause, Is.EqualTo("TOP (5) *"));
            // #190, #191: Skip is OFFSET and Take after it is FETCH, each its own clause.
            var paged = LinqQueryBreakdown.Parse("db.Orders.OrderBy(o => o.OrderDate).Skip(20).Take(10)");
            Assert.That(paged.OrderByClause.Clause, Is.EqualTo("o.OrderDate"));
            Assert.That(paged.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(paged.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(paged.GetSql(), Does.Contain("OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY"));

            var count = LinqQueryBreakdown.Parse("db.Orders.Count(o => o.Total > 100)");
            Assert.That(count.SelectClause.Clause, Is.EqualTo("COUNT(*)"));
            Assert.That(count.WhereClause.Clause, Is.EqualTo("o.Total > 100"));

            Assert.That(LinqQueryBreakdown.Parse("db.Orders.Select(o => o.CustomerId).Distinct()").SelectClause.Clause,
                Is.EqualTo("DISTINCT o.CustomerId"));
        });
    }

    [Test]
    public void Reads_string_methods_and_tables_by_any_name()
    {
        var query = LinqQueryBreakdown.Parse("from c in Customers where c.Name.StartsWith(\"A\") || c.City.Contains(town) select c.Name");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("c.Name"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("Customers c"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("c.Name LIKE 'A%' OR c.City LIKE '%' + @town + '%'"));
        });
    }

    [Test]
    public void A_variable_without_a_value_is_a_parameter_without_one()
    {
        var query = LinqQueryBreakdown.Parse("db.Orders.Where(o => o.CustomerId == customerId)");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("o.CustomerId = @customerId"));
            Assert.That(query.Parameters.ContainsKey("@customerId"), Is.False);
        });
    }

    [Test]
    public void Refuses_a_method_that_could_run_code_with_its_line()
    {
        var ex = Refused("""
            var query = db.Customers
                .Join(db.Orders, c => c.CustomerId, o => o.CustomerId, (c, o) => new { c, o })
                .Where(x => x.o.OrderDate >= since)
                .Where(x => File.Exists(x.c.Name))
                .Select(x => x.c.Name);
            """);

        Assert.Multiple(() =>
        {
            Assert.That(ex.Line, Is.EqualTo(4));
            Assert.That(ex.Message, Does.StartWith("Line 4: File.Exists isn't allowed here."));
        });
    }

    [TestCase("db.Orders.Where(o => o.Customer.Orders.Any())", "isn't allowed here")]
    [TestCase("db.Orders.Include(o => o.Customer)", "Include isn't allowed here")]
    [TestCase("db.Orders.Where(o => { return o.Total > 1; })", "not a block")]
    [TestCase("db.Orders.Where(o => System.IO.File.Exists(o.Path))", "isn't allowed here")]
    [TestCase("db.Orders.Where(o => DateTime.Now.AddDays(1) > o.Due)", "isn't allowed here")]
    [TestCase("db.Orders.Skip(5)", "Skip needs an OrderBy")]
    [TestCase("class Evil { }", "not classes, methods")]
    [TestCase("var orders = db.Orders.ToList();\ndb.Orders.Select(o => o.Total)", "orders isn't a value")]
    [TestCase("db.Orders.Where(o => o.Total > )", "Line 1:")]
    [TestCase("", "There's no C#")]
    public void Refuses_what_it_does_not_read(string csharp, string message)
    {
        Assert.That(Refused(csharp).Message, Does.Contain(message));
    }

    [Test]
    public void TryParse_reports_instead_of_throwing()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LinqQueryBreakdown.TryParse("db.Orders.Where(o => Process.Start(o.Path) != null)", out var none, out var error), Is.False);
            Assert.That(none, Is.Null);
            Assert.That(error, Does.StartWith("Line 1: Process.Start isn't allowed here."));

            Assert.That(LinqQueryBreakdown.TryParse("db.Orders.Select(o => o.Total)", out var query, out var noError), Is.True);
            Assert.That(query!.SelectClause.Clause, Is.EqualTo("o.Total"));
            Assert.That(noError, Is.Null);
        });
    }

    // ---- QueryBreakdown built in code ----

    [Test]
    public void Reads_a_QueryBreakdown_built_clause_by_clause()
    {
        var query = QueryBreakdownCode.Parse(""""
            using SqlTools.Breakdowns.SqlServer;

            // A QueryBreakdown built in code, clause by clause.
            var query = new QueryBreakdown(
                selectClause: """
                    c.CustomerId,
                    c.Name
                    """,
                fromClause: "dbo.Customers c " + "INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId",
                whereClause: "o.OrderDate >= @since");

            query.GroupByClause.Clause = "c.CustomerId, c.Name";
            query.HavingClause.Clause = @"SUM(o.Total) > 1000";
            query.OrderByClause.Clause = "c.Name";
            query.AddParameter("@since", new DateTime(2024, 1, 1));
            """");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause!.ReplaceLineEndings("\n"), Is.EqualTo("c.CustomerId,\nc.Name"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("dbo.Customers c INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("o.OrderDate >= @since"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("c.CustomerId, c.Name"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("SUM(o.Total) > 1000"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("c.Name"));
            Assert.That(query.Parameters["@since"], Is.EqualTo(new DateTime(2024, 1, 1)));
        });
    }

    [Test]
    public void Reads_QueryBreakdown_arguments_in_order()
    {
        var query = QueryBreakdownCode.Parse("var q = new QueryBreakdown(\"Name\", \"Customers\", \"IsActive = 1\", \"Name\");");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("Name"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("Customers"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("IsActive = 1"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("Name"));
        });
    }

    [Test]
    public void Reads_order_by_columns_with_their_directions()
    {
        // #237
        var query = QueryBreakdownCode.Parse("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OrderByClause.Add(\"a\");\nq.OrderByClause.Add(\"b\", SortDirection.Descending);\nq.OrderByClause.Add(\"c\", SortDirection.Ascending);");

        Assert.That(query.OrderByClause.Clause, Is.EqualTo("a, b DESC, c"));
    }

    [TestCase("20", "10", "20", "10")]
    [TestCase("0", "3000000000", "0", "3000000000")]
    public void Reads_whole_numbers_for_offset_and_fetch(string offset, string fetch, string skipped, string returned)
    {
        // #236
        var query = QueryBreakdownCode.Parse($"var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OffsetClause = {offset};\nq.FetchClause = {fetch};");

        Assert.Multiple(() =>
        {
            Assert.That(query.OffsetClause.Clause, Is.EqualTo(skipped));
            Assert.That(query.FetchClause.Clause, Is.EqualTo(returned));
        });
    }

    [TestCase("")]
    [TestCase(".Clause")]
    public void Reads_text_for_a_clause_with_or_without_Clause(string suffix)
    {
        var query = QueryBreakdownCode.Parse($"var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.GroupByClause{suffix} = \"Name\";\nq.OffsetClause{suffix} = \"@skip\";\nq.FetchClause{suffix} = \"10\";");

        Assert.Multiple(() =>
        {
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("Name"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("@skip"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
        });
    }

    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OffsetClause = -1;", "OffsetClause should be a whole number, zero or more")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.FetchClause.Clause = 10;", "FetchClause.Clause should be text in quotes")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.FetchClause = 1.5;", "FetchClause should be a whole number, zero or more")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OrderByClause.Add(\"a\", \"DESC\");", "The direction should be SortDirection.Ascending or SortDirection.Descending")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OrderByClause.Add(\"a\", SortDirection.Up);", "The direction should be SortDirection.Ascending or SortDirection.Descending")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.OrderByClause.Add(1);", "OrderByClause.Add takes a column as text in quotes")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.WhereClause.Add(\"a = 1\");", "isn't allowed here")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nother.FetchClause = 10;", "other isn't the QueryBreakdown")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.Execute();", "Line 2: q.Execute isn't allowed here.")]
    [TestCase("var q = new QueryBreakdown(Load(), \"Customers\");", "selectClause should be text in quotes")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.WhereClause.Clause = File.ReadAllText(\"w.sql\");", "WhereClause.Clause should be text")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nq.WhereClause = 1;", "WhereClause should be text in quotes")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nother.WhereClause = \"x = 1\";", "other isn't the QueryBreakdown")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\");\nother.WhereClause.Clause = \"x = 1\";", "other isn't the QueryBreakdown")]
    [TestCase("var q = new QueryBreakdown(\"Name\");", "needs a SELECT and a FROM")]
    [TestCase("var q = new QueryBreakdown(\"Name\", \"Customers\") { };", "not in { }")]
    [TestCase("var sql = \"Name\";", "Start with new QueryBreakdown")]
    public void Refuses_QueryBreakdown_code_it_does_not_read(string csharp, string message)
    {
        var ex = Assert.Throws<CSharpQueryException>(() => QueryBreakdownCode.Parse(csharp))!;

        Assert.That(ex.Message, Does.Contain(message));
    }
}
