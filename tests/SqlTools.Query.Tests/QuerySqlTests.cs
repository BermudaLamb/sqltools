using System.Text.Json;
using System.Text.Json.Serialization;

namespace SqlTools.Query.Tests;

/// <summary>#256: a QueryConfig written as SQL, in every dialect.</summary>
[TestFixture]
public class QuerySqlTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static readonly DateTime Today = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);

    private static SqlOptions Options(int fiscalYearStartMonth = 1) => new() { Today = Today, FiscalYearStartMonth = fiscalYearStartMonth };

    /// <summary>The paging example from the approved mockup: page 3 of the orders with their customers, 10 to a page.</summary>
    private static QueryConfig Paging()
    {
        var config = new QueryConfig()
            .From("dbo.Customers", "c")
            .Join("dbo.Orders", "o", on: "o.CustomerId = c.CustomerId");
        config.Rows.Add(new Row("c.Name"));
        config.Rows.Add(new Row("o.OrderId"));
        var filters = new FilterGroup(LogicalOperator.And);
        filters.Add(Filter.Where("o.Total", FilterOperator.GreaterThan, 0));
        config.FilterGroups.Add(filters);
        config.OrderBy("o.OrderDate", SortDirection.Desc);
        config.Offset = 20;
        config.RowLimit = 10;
        return config;
    }

    private static IEnumerable<TestCaseData> PagingSql()
    {
        static TestCaseData Case(SqlDialect dialect, string sql) => new TestCaseData(dialect, sql).SetName($"Paging_{dialect}");

        yield return Case(SqlDialect.SqlServer, """
            SELECT [c].[Name],
                   [o].[OrderId]
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON [o].[CustomerId] = [c].[CustomerId]
            WHERE [o].[Total] > 0
            ORDER BY [o].[OrderDate] DESC
            OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY
            """);
        foreach (var dialect in new[] { SqlDialect.PostgreSql, SqlDialect.Redshift })
        {
            yield return Case(dialect, """
                SELECT "c"."Name",
                       "o"."OrderId"
                FROM dbo.Customers c
                INNER JOIN dbo.Orders o ON "o"."CustomerId" = "c"."CustomerId"
                WHERE "o"."Total" > 0
                ORDER BY "o"."OrderDate" DESC
                LIMIT 10 OFFSET 20
                """);
        }

        yield return Case(SqlDialect.Snowflake, """
            SELECT c.Name,
                   o.OrderId
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
            WHERE o.Total > 0
            ORDER BY o.OrderDate DESC
            LIMIT 10 OFFSET 20
            """);
        yield return Case(SqlDialect.Oracle, """
            SELECT "c"."Name",
                   "o"."OrderId"
            FROM "dbo"."Customers" "c"
            INNER JOIN "dbo"."Orders" "o" ON "o"."CustomerId" = "c"."CustomerId"
            WHERE "o"."Total" > 0
            ORDER BY "o"."OrderDate" DESC
            OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY
            """);
        foreach (var dialect in new[] { SqlDialect.MySql, SqlDialect.MariaDb, SqlDialect.BigQuery })
        {
            yield return Case(dialect, """
                SELECT `c`.`Name`,
                       `o`.`OrderId`
                FROM `dbo`.`Customers` `c`
                INNER JOIN `dbo`.`Orders` `o` ON `o`.`CustomerId` = `c`.`CustomerId`
                WHERE `o`.`Total` > 0
                ORDER BY `o`.`OrderDate` DESC
                LIMIT 10 OFFSET 20
                """);
        }

        yield return Case(SqlDialect.Sqlite, """
            SELECT "c"."Name",
                   "o"."OrderId"
            FROM "dbo"."Customers" "c"
            INNER JOIN "dbo"."Orders" "o" ON "o"."CustomerId" = "c"."CustomerId"
            WHERE "o"."Total" > 0
            ORDER BY "o"."OrderDate" DESC
            LIMIT 10 OFFSET 20
            """);
        yield return Case(SqlDialect.SapAse, """
            SELECT [c].[Name],
                   [o].[OrderId]
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON [o].[CustomerId] = [c].[CustomerId]
            WHERE [o].[Total] > 0
            ORDER BY [o].[OrderDate] DESC
            ROWS LIMIT 10 OFFSET 20
            """);
        yield return Case(SqlDialect.SqlAnywhere, """
            SELECT TOP 10 START AT 21 [c].[Name],
                   [o].[OrderId]
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON [o].[CustomerId] = [c].[CustomerId]
            WHERE [o].[Total] > 0
            ORDER BY [o].[OrderDate] DESC
            """);
    }

    [TestCaseSource(nameof(PagingSql))]
    public void Paging_IsWrittenForEachDialect(SqlDialect dialect, string expected) =>
        Assert.That(Paging().ToSql(dialect), Is.EqualTo(expected.ReplaceLineEndings("\n")));

    [Test]
    public void EveryDialect_HasAPagingCase() =>
        Assert.That(PagingSql().Select(c => (SqlDialect)c.Arguments[0]!), Is.EquivalentTo(Enum.GetValues<SqlDialect>()));

    [TestCase(SqlDialect.SqlServer, "SELECT TOP (5) [o]", null)]
    [TestCase(SqlDialect.SapAse, "SELECT TOP 5 [o]", null)]
    [TestCase(SqlDialect.SqlAnywhere, "SELECT TOP 5 [o]", null)]
    [TestCase(SqlDialect.Oracle, "SELECT \"o\"", "FETCH FIRST 5 ROWS ONLY")]
    [TestCase(SqlDialect.PostgreSql, "SELECT \"o\"", "LIMIT 5")]
    [TestCase(SqlDialect.Snowflake, "SELECT o.", "LIMIT 5")]
    [TestCase(SqlDialect.MySql, "SELECT `o`", "LIMIT 5")]
    [TestCase(SqlDialect.MariaDb, "SELECT `o`", "LIMIT 5")]
    [TestCase(SqlDialect.Sqlite, "SELECT \"o\"", "LIMIT 5")]
    [TestCase(SqlDialect.BigQuery, "SELECT `o`", "LIMIT 5")]
    [TestCase(SqlDialect.Redshift, "SELECT \"o\"", "LIMIT 5")]
    public void ARowLimitWithoutAnOffset_IsTopOrLimit(SqlDialect dialect, string start, string? end)
    {
        var config = new QueryConfig().From("Orders", "o").OrderBy("o.Total", SortDirection.Desc);
        config.Rows.Add(new Row("o.OrderId"));
        config.RowLimit = 5;

        var sql = config.ToSql(dialect);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith(start));
            Assert.That(sql, end is null ? Does.EndWith(" DESC") : Does.EndWith("\n" + end));
        });
    }

    [TestCase(SqlDialect.SqlServer, "ORDER BY (SELECT NULL)\nOFFSET 30 ROWS")]
    [TestCase(SqlDialect.Oracle, "\nOFFSET 30 ROWS")]
    [TestCase(SqlDialect.PostgreSql, "\nOFFSET 30")]
    [TestCase(SqlDialect.Redshift, "\nOFFSET 30")]
    [TestCase(SqlDialect.Snowflake, "\nLIMIT NULL OFFSET 30")]
    [TestCase(SqlDialect.MySql, "\nLIMIT 18446744073709551615 OFFSET 30")]
    [TestCase(SqlDialect.MariaDb, "\nLIMIT 18446744073709551615 OFFSET 30")]
    [TestCase(SqlDialect.Sqlite, "\nLIMIT -1 OFFSET 30")]
    [TestCase(SqlDialect.BigQuery, "\nLIMIT 9223372036854775807 OFFSET 30")]
    [TestCase(SqlDialect.SapAse, "\nROWS LIMIT 2147483647 OFFSET 30")]
    [TestCase(SqlDialect.SqlAnywhere, "FROM Orders o")]
    public void AnOffsetWithoutALimit_SkipsAndReturnsTheRest(SqlDialect dialect, string end)
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Offset = 30;

        var result = QuerySql.Write(config, dialect);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Does.EndWith(end));
            Assert.That(result.Notes, Has.Some.Contains("no fixed order"));
            if (dialect == SqlDialect.SqlAnywhere)
            {
                Assert.That(result.Sql, Does.StartWith("SELECT TOP ALL START AT 31 *"));
            }
        });
    }

    [Test]
    public void SapAseWithAnOffset_SaysWhichVersionItNeeds() =>
        Assert.That(QuerySql.Write(Paging(), SqlDialect.SapAse).Notes, Has.Some.Contains("16.0 SP03"));

    /// <summary>The joins example from the mockup: grouping, sums, a parameter and HAVING.</summary>
    private static QueryConfig Joins()
    {
        var config = new QueryConfig()
            .From("dbo.Customers", "c")
            .Join("dbo.Orders", "o", on: "o.CustomerId = c.CustomerId");
        config.Rows.Add(new Row("c.CustomerId"));
        config.Rows.Add(new Row("c.Name"));
        config.Values.Add(new Value("OrderCount", "COUNT(o.OrderId)"));
        config.Values.Add(new Value("Revenue", "SUM(o.Total)"));
        var filters = new FilterGroup(LogicalOperator.And);
        filters.Add(Filter.Where("o.OrderDate", FilterOperator.GreaterThanOrEqualTo, new Parameter("@since")));
        config.FilterGroups.Add(filters);
        config.Having("Revenue", FilterOperator.GreaterThan, 1000);
        config.OrderBy("Revenue", SortDirection.Desc);
        return config;
    }

    [Test]
    public void Joins_GroupingAndHaving_SqlServer()
    {
        var result = QuerySql.Write(Joins(), SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Is.EqualTo("""
                SELECT [c].[CustomerId],
                       [c].[Name],
                       COUNT([o].[OrderId]) AS [OrderCount],
                       SUM([o].[Total]) AS [Revenue]
                FROM dbo.Customers c
                INNER JOIN dbo.Orders o ON [o].[CustomerId] = [c].[CustomerId]
                WHERE [o].[OrderDate] >= @since
                GROUP BY [c].[CustomerId], [c].[Name]
                HAVING SUM([o].[Total]) > 1000
                ORDER BY [Revenue] DESC
                """.ReplaceLineEndings("\n")));
            Assert.That(result.Where, Is.EqualTo("[o].[OrderDate] >= @since"));
            Assert.That(result.Having, Is.EqualTo("SUM([o].[Total]) > 1000"));
            Assert.That(result.Parameters, Is.EqualTo(new[] { "since" }));
            Assert.That(result.Notes, Is.Empty);
        });
    }

    [TestCase(SqlDialect.PostgreSql, "(\"o\".\"OrderDate\" >= $1 AND \"o\".\"OrderDate\" < $2) OR \n\"o\".\"Total\" > $1")]
    [TestCase(SqlDialect.Redshift, "(\"o\".\"OrderDate\" >= $1 AND \"o\".\"OrderDate\" < $2) OR \n\"o\".\"Total\" > $1")]
    [TestCase(SqlDialect.Oracle, "(\"o\".\"OrderDate\" >= :since AND \"o\".\"OrderDate\" < :most) OR \n\"o\".\"Total\" > :since")]
    [TestCase(SqlDialect.Snowflake, "(o.OrderDate >= :since AND o.OrderDate < :most) OR \no.Total > :since")]
    [TestCase(SqlDialect.SqlAnywhere, "([o].[OrderDate] >= :since AND [o].[OrderDate] < :most) OR \n[o].[Total] > :since")]
    [TestCase(SqlDialect.BigQuery, "(`o`.`OrderDate` >= @since AND `o`.`OrderDate` < @most) OR \n`o`.`Total` > @since")]
    [TestCase(SqlDialect.SqlServer, "([o].[OrderDate] >= @since AND [o].[OrderDate] < @most) OR \n[o].[Total] > @since")]
    public void Parameters_AreWrittenAsTheDialectNamesThem(SqlDialect dialect, string where)
    {
        var config = new QueryConfig().From("Orders", "o");
        var either = new FilterGroup(LogicalOperator.Or);
        either.Add(new Filter(0, FilterType.Conditions, [], [
            new FilterCondition { Operator = FilterOperator.GreaterThanOrEqualTo, Values = [new Parameter("since")], LogicalOperator = LogicalOperator.And },
            new FilterCondition { Operator = FilterOperator.LessThan, Values = [new Parameter(":most")] },
        ], DatePart.Continuous, false, 0, 0)
        { Column = "o.OrderDate" });
        either.Add(Filter.Where("o.Total", FilterOperator.GreaterThan, new Parameter("since")));
        config.FilterGroups.Add(either);

        var result = QuerySql.Write(config, dialect);

        Assert.Multiple(() =>
        {
            Assert.That(result.Where, Is.EqualTo(where));
            Assert.That(result.Parameters, Is.EqualTo(new[] { "since", "most" }));
        });
    }

    [TestCase(SqlDialect.SqlServer, DatePart.Year, "DATEADD(year, DATEDIFF(year, '19000101', [o].[OrderDate]), '19000101')")]
    [TestCase(SqlDialect.SqlServer, DatePart.Quarter, "DATEADD(quarter, DATEDIFF(quarter, '19000101', [o].[OrderDate]), '19000101')")]
    [TestCase(SqlDialect.SqlServer, DatePart.Month, "DATEADD(month, DATEDIFF(month, '19000101', [o].[OrderDate]), '19000101')")]
    [TestCase(SqlDialect.SqlServer, DatePart.Week, "DATEADD(day, DATEDIFF(day, '19000101', [o].[OrderDate]) / 7 * 7, '19000101')")]
    [TestCase(SqlDialect.SqlServer, DatePart.Day, "CAST([o].[OrderDate] AS DATE)")]
    [TestCase(SqlDialect.SapAse, DatePart.Month, "DATEADD(month, DATEDIFF(month, '19000101', [o].[OrderDate]), '19000101')")]
    [TestCase(SqlDialect.SqlAnywhere, DatePart.Month, "DATEADD(month, DATEDIFF(month, '19000101', [o].[OrderDate]), '19000101')")]
    [TestCase(SqlDialect.PostgreSql, DatePart.Week, "DATE_TRUNC('week', \"o\".\"OrderDate\")")]
    [TestCase(SqlDialect.PostgreSql, DatePart.Month, "DATE_TRUNC('month', \"o\".\"OrderDate\")")]
    [TestCase(SqlDialect.Redshift, DatePart.Quarter, "DATE_TRUNC('quarter', \"o\".\"OrderDate\")")]
    [TestCase(SqlDialect.Snowflake, DatePart.Year, "DATE_TRUNC('year', o.OrderDate)")]
    [TestCase(SqlDialect.Oracle, DatePart.Year, "TRUNC(\"o\".\"OrderDate\", 'YYYY')")]
    [TestCase(SqlDialect.Oracle, DatePart.Quarter, "TRUNC(\"o\".\"OrderDate\", 'Q')")]
    [TestCase(SqlDialect.Oracle, DatePart.Week, "TRUNC(\"o\".\"OrderDate\", 'IW')")]
    [TestCase(SqlDialect.Oracle, DatePart.Day, "TRUNC(\"o\".\"OrderDate\", 'DD')")]
    [TestCase(SqlDialect.MySql, DatePart.Year, "MAKEDATE(YEAR(`o`.`OrderDate`), 1)")]
    [TestCase(SqlDialect.MySql, DatePart.Month, "DATE_SUB(DATE(`o`.`OrderDate`), INTERVAL (DAYOFMONTH(`o`.`OrderDate`) - 1) DAY)")]
    [TestCase(SqlDialect.MariaDb, DatePart.Quarter, "(MAKEDATE(YEAR(`o`.`OrderDate`), 1) + INTERVAL (QUARTER(`o`.`OrderDate`) - 1) QUARTER)")]
    [TestCase(SqlDialect.MySql, DatePart.Week, "DATE_SUB(DATE(`o`.`OrderDate`), INTERVAL WEEKDAY(`o`.`OrderDate`) DAY)")]
    [TestCase(SqlDialect.MySql, DatePart.Day, "DATE(`o`.`OrderDate`)")]
    [TestCase(SqlDialect.Sqlite, DatePart.Year, "date(\"o\".\"OrderDate\", 'start of year')")]
    [TestCase(SqlDialect.Sqlite, DatePart.Month, "date(\"o\".\"OrderDate\", 'start of month')")]
    [TestCase(SqlDialect.Sqlite, DatePart.Week, "date(\"o\".\"OrderDate\", 'weekday 0', '-6 days')")]
    [TestCase(SqlDialect.Sqlite, DatePart.Quarter, "date(\"o\".\"OrderDate\", 'start of month', '-' || ((CAST(strftime('%m', \"o\".\"OrderDate\") AS INTEGER) - 1) % 3) || ' months')")]
    [TestCase(SqlDialect.BigQuery, DatePart.Month, "DATE_TRUNC(`o`.`OrderDate`, MONTH)")]
    [TestCase(SqlDialect.BigQuery, DatePart.Week, "DATE_TRUNC(`o`.`OrderDate`, ISOWEEK)")]
    [TestCase(SqlDialect.BigQuery, DatePart.Day, "DATE_TRUNC(`o`.`OrderDate`, DAY)")]
    // A fiscal year that starts in January is the calendar year.
    [TestCase(SqlDialect.PostgreSql, DatePart.FiscalYear, "DATE_TRUNC('year', \"o\".\"OrderDate\")")]
    public void ARowsDatePart_IsTheStartOfItsPeriod_AndIsGroupedBy(SqlDialect dialect, DatePart part, string expression)
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Rows.Add(new Row("o.OrderDate") { DatePart = part });
        config.Values.Add(new Value("Orders", "COUNT(*)"));

        var sql = config.ToSql(dialect, Options());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith($"SELECT {expression} AS "), "Named after its column");
            Assert.That(sql, Does.Contain($"\nGROUP BY {expression}\nORDER BY {expression} ASC"));
        });
    }

    [TestCase(SqlDialect.SqlServer, DatePart.FiscalYear, "DATEADD(month, 6, DATEADD(year, DATEDIFF(year, '19000101', DATEADD(month, -6, [o].[OrderDate])), '19000101'))")]
    [TestCase(SqlDialect.PostgreSql, DatePart.FiscalQuarter, "(DATE_TRUNC('quarter', (\"o\".\"OrderDate\" + INTERVAL '-6 months')) + INTERVAL '6 months')")]
    [TestCase(SqlDialect.Oracle, DatePart.FiscalYear, "ADD_MONTHS(TRUNC(ADD_MONTHS(\"o\".\"OrderDate\", -6), 'YYYY'), 6)")]
    [TestCase(SqlDialect.MySql, DatePart.FiscalYear, "DATE_ADD(MAKEDATE(YEAR(DATE_ADD(`o`.`OrderDate`, INTERVAL -6 MONTH)), 1), INTERVAL 6 MONTH)")]
    [TestCase(SqlDialect.Sqlite, DatePart.FiscalYear, "date(date(date(\"o\".\"OrderDate\", '-6 months'), 'start of year'), '+6 months')")]
    [TestCase(SqlDialect.BigQuery, DatePart.FiscalYear, "DATE_ADD(DATE_TRUNC(DATE_ADD(`o`.`OrderDate`, INTERVAL -6 MONTH), YEAR), INTERVAL 6 MONTH)")]
    [TestCase(SqlDialect.Snowflake, DatePart.FiscalQuarter, "DATEADD(month, 6, DATE_TRUNC('quarter', DATEADD(month, -6, o.OrderDate)))")]
    public void AFiscalPeriod_IsTheCalendarOneMovedByTheStartMonth(SqlDialect dialect, DatePart part, string expression)
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Rows.Add(new Row("o.OrderDate", "Period") { DatePart = part });

        Assert.That(config.ToSql(dialect, Options(fiscalYearStartMonth: 7)), Does.StartWith($"SELECT {expression} AS "));
    }

    [Test]
    public void ColumnsByNumber_AreReadFromTheFromTable()
    {
        var config = new QueryConfig().From("dbo.Orders", "o");
        config.Rows.Add(new Row(2, "Region", SortDirection.Desc));
        config.Values.Add(new Value("Total", "SUM({3})", 3));
        config.FilterGroups.Add(new FilterGroup([Filter.In(2, "East", "West")], LogicalOperator.And));
        config.RowLimit = 10;
        var options = new SqlOptions { Columns = { [2] = "Region", [3] = "Amount" } };

        Assert.That(config.ToSql(SqlDialect.SqlServer, options), Is.EqualTo("""
            SELECT TOP (10) [o].[Region] AS [Region],
                   SUM([o].[Amount]) AS [Total]
            FROM dbo.Orders o
            WHERE [o].[Region] IN ('East', 'West')
            GROUP BY [o].[Region]
            ORDER BY [o].[Region] DESC
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void ACalculation_CanNameItsColumnsInBraces_AndLeavesQuotedTextAlone()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Values.Add(new Value("Note", "MAX(CASE WHEN {o.Region} = 'o.Region' THEN o.Amount ELSE {1} END)"));

        Assert.That(config.ToSql(SqlDialect.PostgreSql, new SqlOptions { Columns = { [1] = "Fallback" } }),
            Does.StartWith("SELECT MAX(CASE WHEN \"o\".\"Region\" = 'o.Region' THEN \"o\".\"Amount\" ELSE \"o\".\"Fallback\" END) AS \"Note\""));
    }

    [Test]
    public void AnUnqualifiedColumn_GetsTheTablesShortName_WhenThereIsOneTable()
    {
        var one = new QueryConfig().From("Orders", "o");
        one.Rows.Add(new Row("Region"));
        var two = new QueryConfig().From("Orders", "o").CrossJoin("Regions", "r");
        two.Rows.Add(new Row("Region"));

        Assert.Multiple(() =>
        {
            Assert.That(one.ToSql(SqlDialect.SqlServer), Does.StartWith("SELECT [o].[Region]\n"));
            Assert.That(two.ToSql(SqlDialect.SqlServer), Does.StartWith("SELECT [Region]\nFROM Orders o\nCROSS JOIN Regions r"));
        });
    }

    [Test]
    public void EachKindOfJoin_HasItsWords()
    {
        var config = new QueryConfig()
            .From("Customers", "c")
            .LeftJoin("Orders", "o", "o.CustomerId = c.Id AND o.Status <> 'gone' AND o.Total >= -1.5")
            .RightJoin("Notes", "n", "n.CustomerId = c.Id")
            .FullJoin("Calls", "k", "k.CustomerId != c.Id")
            .CrossJoin("Regions");

        var result = QuerySql.Write(config, SqlDialect.MySql);

        Assert.Multiple(() =>
        {
            Assert.That(result.Sql, Does.Contain("\nLEFT JOIN `Orders` `o` ON `o`.`CustomerId` = `c`.`Id` AND `o`.`Status` <> 'gone' AND `o`.`Total` >= -1.5"));
            Assert.That(result.Sql, Does.Contain("\nRIGHT JOIN `Notes` `n` ON `n`.`CustomerId` = `c`.`Id`"));
            Assert.That(result.Sql, Does.Contain("\nFULL JOIN `Calls` `k` ON `k`.`CustomerId` <> `c`.`Id`"));
            Assert.That(result.Sql, Does.EndWith("\nCROSS JOIN `Regions`"));
            Assert.That(result.Notes, Has.Some.Contains("no FULL JOIN"));
            Assert.That(QuerySql.Write(config, SqlDialect.Sqlite).Notes, Has.Some.Contains("SQLite 3.39"));
        });
    }

    [TestCase("o.CustomerId")]
    [TestCase("o.CustomerId = ")]
    [TestCase("o.CustomerId = c.Id OR o.X = c.Y")]
    [TestCase("o.CustomerId = c.Id; DROP TABLE x")]
    [TestCase("1 = 1")]
    [TestCase("o.Name = 'unclosed")]
    [TestCase("o.CustomerId = c.Id AND")]
    public void AJoinsOn_IsColumnsCompared(string on) =>
        Assert.That(() => new QueryConfig().From("Customers", "c").Join("Orders", "o", on),
            Throws.ArgumentException.With.Message.Contains("columns compared"));

    [Test]
    public void ACrossJoin_HasNoOn() =>
        Assert.That(() => new TableJoin(JoinType.Cross, "Regions", "r", "r.Id = c.RegionId"), Throws.ArgumentException);

    [TestCase("dbo.Orders; DROP")]
    [TestCase("a.b.c.d")]
    [TestCase("")]
    public void ATablesName_IsPlain(string table) =>
        Assert.That(() => new QueryConfig().From(table, "o"), Throws.ArgumentException);

    [TestCase("o-x")]
    [TestCase("o x")]
    public void ATablesShortName_IsPlain(string alias) =>
        Assert.That(() => new QueryConfig().From("Orders", alias), Throws.ArgumentException.With.Message.Contains("short name"));

    [TestCase("o.Total x")]
    [TestCase("a.b.c")]
    [TestCase("o.[Total]")]
    public void ARowsColumn_IsPlain(string column) =>
        Assert.That(() => new Row(column), Throws.ArgumentException);

    [Test]
    public void Problems_AreExplained()
    {
        var noTable = new QueryConfig();
        var unknown = new QueryConfig().From("Orders", "o");
        unknown.Rows.Add(new Row("x.Total"));
        var noName = new QueryConfig().From("Orders", "o");
        noName.Rows.Add(new Row(9));
        var badFilter = new QueryConfig().From("Orders", "o");
        badFilter.FilterGroups.Add(new FilterGroup([new Filter(1, FilterType.Conditions, ["x"], [], DatePart.Continuous, false, 0, 0)], LogicalOperator.And));
        var noCalculation = new QueryConfig().From("Orders", "o");
        noCalculation.Values.Add(new Value("X", ""));

        Assert.Multiple(() =>
        {
            Assert.That(() => noTable.ToSql(SqlDialect.SqlServer), Throws.TypeOf<QuerySqlException>().With.Message.Contains("Add a table"));
            Assert.That(() => unknown.ToSql(SqlDialect.SqlServer), Throws.TypeOf<QuerySqlException>().With.Message.Contains("x in x.Total isn't a table in the query"));
            Assert.That(() => noName.ToSql(SqlDialect.SqlServer), Throws.TypeOf<QuerySqlException>().With.Message.Contains("Column 9 has no name"));
            Assert.That(() => badFilter.ToSql(SqlDialect.SqlServer, new SqlOptions { Columns = { [1] = "A" } }),
                Throws.TypeOf<QuerySqlException>().With.Message.StartsWith("Filter 1 in filter group 1 (column 1, Conditions): A Conditions filter needs a condition"));
            Assert.That(() => noCalculation.ToSql(SqlDialect.SqlServer), Throws.TypeOf<QuerySqlException>().With.Message.Contains("Value X has no calculation"));
            Assert.That(() => noTable.ToSql(SqlDialect.SqlServer, new SqlOptions { FiscalYearStartMonth = 13 }), Throws.TypeOf<QuerySqlException>().With.Message.Contains("1 to 12"));
            Assert.That(() => noTable.Offset = -1, Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [TestCase(FilterOperator.Equals, "= 'A'")]
    [TestCase(FilterOperator.NotEquals, "<> 'A'")]
    [TestCase(FilterOperator.LessThan, "< 'A'")]
    [TestCase(FilterOperator.LessThanOrEqualTo, "<= 'A'")]
    [TestCase(FilterOperator.GreaterThan, "> 'A'")]
    [TestCase(FilterOperator.GreaterThanOrEqualTo, ">= 'A'")]
    [TestCase(FilterOperator.Contains, "LIKE '%A%'")]
    [TestCase(FilterOperator.StartsWith, "LIKE 'A%'")]
    [TestCase(FilterOperator.EndsWith, "LIKE '%A'")]
    public void EachComparison_IsWritten(FilterOperator comparison, string sql)
    {
        var config = new QueryConfig().From("Customers", "c");
        config.FilterGroups.Add(new FilterGroup([Filter.Where("c.Name", comparison, "A")], LogicalOperator.And));

        Assert.That(QuerySql.Write(config, SqlDialect.SqlServer).Where, Is.EqualTo($"[c].[Name] {sql}"));
    }

    [Test]
    public void Between_HasTwoValues()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.FilterGroups.Add(new FilterGroup([Filter.Where("o.Total", FilterOperator.Between, 10, 20.5)], LogicalOperator.And));

        Assert.Multiple(() =>
        {
            Assert.That(QuerySql.Write(config, SqlDialect.Oracle).Where, Is.EqualTo("\"o\".\"Total\" BETWEEN 10 AND 20.5"));
            Assert.That(() => Filter.Where("o.Total", FilterOperator.Between, 10), Throws.ArgumentException.With.Message.Contains("two values"));
            Assert.That(() => Filter.Where("o.Total", FilterOperator.GreaterThan, 1, 2), Throws.ArgumentException.With.Message.Contains("one value"));
            Assert.That(() => Filter.Where("o.Total", FilterOperator.Contains, 5), Throws.ArgumentException.With.Message.Contains("some text"));
            Assert.That(() => Filter.Where("o.Total", FilterOperator.Equals, [null!]), Throws.ArgumentException.With.Message.Contains("NULL"));
        });
    }

    [TestCase(SqlDialect.SqlServer, "[c].[Name] IN ('O''Neil', 'a\\b') AND [c].[Active] = 1 AND [c].[Since] = '2026-01-31'")]
    [TestCase(SqlDialect.Oracle, "\"c\".\"Name\" IN ('O''Neil', 'a\\b') AND \"c\".\"Active\" = 1 AND \"c\".\"Since\" = DATE '2026-01-31'")]
    [TestCase(SqlDialect.PostgreSql, "\"c\".\"Name\" IN ('O''Neil', 'a\\b') AND \"c\".\"Active\" = true AND \"c\".\"Since\" = '2026-01-31'")]
    [TestCase(SqlDialect.Snowflake, "c.Name IN ('O''Neil', 'a\\\\b') AND c.Active = TRUE AND c.Since = '2026-01-31'")]
    [TestCase(SqlDialect.MySql, "`c`.`Name` IN ('O''Neil', 'a\\\\b') AND `c`.`Active` = TRUE AND `c`.`Since` = '2026-01-31'")]
    [TestCase(SqlDialect.BigQuery, "`c`.`Name` IN ('O\\'Neil', 'a\\\\b') AND `c`.`Active` = TRUE AND `c`.`Since` = '2026-01-31'")]
    [TestCase(SqlDialect.Sqlite, "\"c\".\"Name\" IN ('O''Neil', 'a\\b') AND \"c\".\"Active\" = 1 AND \"c\".\"Since\" = '2026-01-31'")]
    public void Literals_AreWrittenAsTheDialectWritesThem(SqlDialect dialect, string where)
    {
        var config = new QueryConfig().From("Customers", "c");
        var filters = new FilterGroup();
        filters.Add(Filter.In("c.Name", "O'Neil", "a\\b"));
        filters.Add(Filter.In("c.Active", true));
        filters.Add(Filter.In("c.Since", "2026-01-31"));
        config.FilterGroups.Add(filters);

        Assert.That(QuerySql.Write(config, dialect).Where, Is.EqualTo(where));
    }

    [TestCase(DatePart.Day, -7, 7, "2026-11-26", "2026-12-03")]
    [TestCase(DatePart.Week, 0, 1, "2026-11-30", "2026-12-07")]
    [TestCase(DatePart.Month, -3, 3, "2026-09-01", "2026-12-01")]
    [TestCase(DatePart.Quarter, -1, 1, "2026-07-01", "2026-10-01")]
    [TestCase(DatePart.Year, 0, 1, "2026-01-01", "2027-01-01")]
    [TestCase(DatePart.FiscalYear, 0, 1, "2026-07-01", "2027-07-01")]
    [TestCase(DatePart.FiscalQuarter, 0, 1, "2026-10-01", "2027-01-01")]
    [TestCase(DatePart.FiscalQuarter, -1, -1, "2026-04-01", "2026-07-01")]
    public void ATimeframe_CountsFromToday(DatePart part, int offset, int count, string start, string end)
    {
        var config = new QueryConfig().From("Orders", "o");
        config.FilterGroups.Add(new FilterGroup([Filter.Timeframe("o.OrderDate", part, offset, count)], LogicalOperator.And));

        Assert.That(QuerySql.Write(config, SqlDialect.SqlServer, Options(fiscalYearStartMonth: 7)).Where,
            Is.EqualTo($"[o].[OrderDate] >= '{start}' AND [o].[OrderDate] < '{end}'"));
    }

    [Test]
    public void PeriodsAndGroups_AreBracketedAsTheVisitorsBracketThem()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.FilterGroups.Add(new FilterGroup([Filter.InPeriods("o.OrderDate", DatePart.FiscalYear, "FY2025", "FY2026")], LogicalOperator.And));
        config.FilterGroups.Add(new FilterGroup([Filter.NotIn("o.Region", "East"), Filter.NotIn("o.Region", "West", "North")], LogicalOperator.Or));

        Assert.That(QuerySql.Write(config, SqlDialect.SqlServer, Options(fiscalYearStartMonth: 7)).Where, Is.EqualTo(
            "(([o].[OrderDate] >= '2024-07-01' AND [o].[OrderDate] < '2025-07-01') OR \n([o].[OrderDate] >= '2025-07-01' AND [o].[OrderDate] < '2026-07-01'))"
            + " AND ([o].[Region] != 'East' OR \n[o].[Region] NOT IN ('West', 'North'))"));
    }

    [Test]
    public void Having_CanNameARowAColumnOrACalculation_AndCombineGroups()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Rows.Add(new Row("o.Region", "Area"));
        config.Values.Add(new Value("Total", "SUM(o.Amount)"));
        config.Having("Total", FilterOperator.Between, 10, 20)
            .Having("Area", FilterOperator.NotEquals, "North")
            .Having("COUNT(*)", FilterOperator.GreaterThan, 2);
        config.HavingGroups.Add(new FilterGroup([Filter.In("o.Region", "East"), Filter.In("o.Region", "West")], LogicalOperator.Or));

        var result = QuerySql.Write(config, SqlDialect.SqlServer);

        Assert.Multiple(() =>
        {
            Assert.That(config.HavingGroups, Has.Count.EqualTo(2), "Each Having adds to the last AND group");
            Assert.That(result.Having, Is.EqualTo(
                "SUM([o].[Amount]) BETWEEN 10 AND 20 AND [o].[Region] <> 'North' AND COUNT(*) > 2 AND ([o].[Region] = 'East' OR \n[o].[Region] = 'West')"));
        });
    }

    [Test]
    public void Sorts_CanNameARowOrAValue_OrAColumn()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Rows.Add(new Row("o.Region", "Area"));
        config.Values.Add(new Value("Total", "SUM(o.Amount)"));
        config.OrderBy("total", SortDirection.Desc).OrderBy("Area").OrderBy("o.Region");

        Assert.That(config.ToSql(SqlDialect.PostgreSql), Does.EndWith("\nORDER BY \"Total\" DESC, \"Area\" ASC, \"o\".\"Region\" ASC"));
    }

    [Test]
    public void TheNotes_SayWhatIsLeftOut()
    {
        var config = new QueryConfig().From("Orders", "o");
        config.Values.Add(new Value("Total", "SUM(o.Amount)", [], [], [new CalculationFilterGroup([new CalculationFilter(1, [], [5], [])], LogicalOperator.And)]));
        config.WithTotals = true;

        var notes = QuerySql.Write(config, SqlDialect.SqlServer).Notes;

        Assert.Multiple(() =>
        {
            Assert.That(notes, Has.Some.Contains("WithTotals"));
            Assert.That(notes, Has.Some.Contains("Value Total has filter groups of its own"));
        });
    }

    [Test]
    public void TheNewParts_GoThroughJson_AndWriteTheSameSql()
    {
        var config = Joins();
        config.Offset = 20;
        config.RowLimit = 10;
        config.Rows.Add(new Row("o.OrderDate", "Month") { DatePart = DatePart.Month });

        var json = JsonSerializer.Serialize(config, WebJson);
        var back = JsonSerializer.Deserialize<QueryConfig>(json, WebJson)!;

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Contain("\"from\":{\"table\":\"dbo.Customers\",\"alias\":\"c\"}"));
            Assert.That(json, Does.Contain("\"joins\":[{\"type\":\"Inner\",\"table\":\"dbo.Orders\",\"alias\":\"o\",\"on\":\"o.CustomerId = c.CustomerId\"}]"));
            Assert.That(json, Does.Contain("\"orderBy\":[{\"column\":\"Revenue\",\"direction\":\"Desc\"}]"));
            Assert.That(json, Does.Contain("\"having\":[{"));
            Assert.That(json, Does.Contain("{\"parameter\":\"since\"}"));
            Assert.That(JsonSerializer.Serialize(back, WebJson), Is.EqualTo(json));
            foreach (var dialect in Enum.GetValues<SqlDialect>())
            {
                Assert.That(back.ToSql(dialect, Options()), Is.EqualTo(config.ToSql(dialect, Options())), dialect.ToString());
            }
        });
    }

    [Test]
    public void TheMockupsJson_Binds()
    {
        const string json = """
            {
              "from": { "table": "dbo.Customers", "alias": "c" },
              "joins": [ { "type": "Inner", "table": "dbo.Orders", "alias": "o", "on": "o.CustomerId = c.CustomerId" } ],
              "rows": [ { "column": "c.Name" }, { "column": "o.OrderId" } ],
              "values": [],
              "filterGroups": [ { "logicalOperator": "And", "filters": [
                { "column": "o.Total", "filterType": "Conditions", "values": [], "conditions": [ { "operator": "GreaterThan", "values": [0] } ] } ] } ],
              "orderBy": [ { "column": "o.OrderDate", "direction": "Desc" } ],
              "offset": 20,
              "rowLimit": 10
            }
            """;

        var config = JsonSerializer.Deserialize<QueryConfig>(json, WebJson)!;

        Assert.That(config.ToSql(SqlDialect.SqlServer), Is.EqualTo(Paging().ToSql(SqlDialect.SqlServer)));
    }

    [Test]
    public void AParameterInJson_IsOnlyTheParameterField()
    {
        var config = JsonSerializer.Deserialize<QueryConfig>("""
            { "from": { "table": "T" }, "rows": [], "values": [], "filterGroups": [ { "filters": [
              { "column": "T.A", "filterType": "List", "values": [ { "parameter": "x", "other": 1 } ], "conditions": [] } ] } ] }
            """, WebJson)!;

        Assert.That(() => config.ToSql(SqlDialect.SqlServer), Throws.TypeOf<QuerySqlException>().With.Message.Contains("{ \"parameter\": \"name\" }"));
    }

    [TestCase("@since")]
    [TestCase(":since")]
    [TestCase("since")]
    public void AParametersName_LosesItsPrefix(string name) =>
        Assert.That(new Parameter(name).Name, Is.EqualTo("since"));

    [TestCase("")]
    [TestCase("@")]
    [TestCase("a b")]
    public void AParametersName_IsPlain(string name) =>
        Assert.That(() => new Parameter(name), Throws.ArgumentException);
}
