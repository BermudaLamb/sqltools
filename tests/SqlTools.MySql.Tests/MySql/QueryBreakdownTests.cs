using SqlTools.Breakdowns.MySql;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: MySQL SELECT breakdowns.
/// </summary>
[TestFixture]
public class QueryBreakdownTests
{
    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    private static string[] Names(QueryBreakdown query) => query.ParameterList.Select(p => p.Name).ToArray();

    [Test]
    public void Parse_SplitsTheClauses()
    {
        var query = QueryBreakdown.Parse("SELECT id, name FROM employees WHERE dept_id = 10 ORDER BY name");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id, name"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("dept_id = 10"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [TestCase("CREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\nEND")]
    [TestCase("# mine\nCREATE PROCEDURE p()\nBEGIN\n  SELECT 1;\nEND")]
    [TestCase("create definer = `a`@`b` function f() RETURNS INT RETURN (SELECT 1)")]
    public void TryParse_AStoredProgram_IsNotItsBodysQuery(string sql)
    {
        // #214: the CREATE was taken for setup before the SELECT.
        var parsed = QueryBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement must start with WITH or SELECT."));
        });
    }

    [Test]
    public void Parse_StillTakesOffSetupStatements() =>
        Assert.That(QueryBreakdown.Parse("SET @a = 1; SELECT @a").SetupClauses, Is.EqualTo(new[] { "SET @a = 1;" }));

    [Test]
    public void GetFormattedSql_ReadsMySqlsCommentsStringsAndOperators()
    {
        // #214: the # comment stays on a line of its own.
        var query = QueryBreakdown.Parse("SELECT a # note\nFROM t WHERE a <=> ? AND b = 'it\\'s'");

        Assert.That(Lines(query.GetFormattedSql()),
            Is.EqualTo("SELECT\n    # note\n    a\nFROM\n    t\nWHERE\n    a <=> ?\n    AND b = 'it\\'s'"));
    }

    [Test]
    public void Parse_LeavesOutTheClosingSemicolon() =>
        Assert.That(QueryBreakdown.Parse("SELECT id FROM employees;").FromClause.Clause, Is.EqualTo("employees"));

    [Test]
    public void Parse_LimitWithOffset_AfterOrderBy()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t ORDER BY id LIMIT 10 OFFSET 20");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("20"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)),
                Is.EqualTo("SELECT \n     id\nFROM \n     t\nORDER BY \n     id\nLIMIT 10 OFFSET 20\n"));
        });
    }

    [Test]
    public void Parse_LimitWithComma_TakesTheOffsetFirst_AndNeedsNoOrderBy()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t LIMIT 5, 10");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingOrderByClause, Is.False);
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("5"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)),
                Is.EqualTo("SELECT \n     id\nFROM \n     t\nLIMIT 10 OFFSET 5\n"));
        });
    }

    [Test]
    public void Parse_LimitAlone_IsTheFetch()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE a = 1 LIMIT 3");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("3"));
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith("WHERE \n     a = 1\nLIMIT 3\n"));
        });
    }

    [Test]
    public void Parse_AllRowsCount_IsAnOffsetAlone_AndIsWrittenBack()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t LIMIT 18446744073709551615 OFFSET 7");

        Assert.Multiple(() =>
        {
            Assert.That(query.IsUsingFetchClause, Is.False);
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("7"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith("\nLIMIT 18446744073709551615 OFFSET 7\n"));
        });
    }

    [Test]
    public void GetSql_OffsetSetInCode_UsesTheAllRowsCount()
    {
        var query = new QueryBreakdown("id", "t");
        query.OffsetClause.Clause = "7";

        Assert.That(Lines(query.GetSql(includeSetupFinish: false)),
            Is.EqualTo("SELECT \n     id\nFROM \n     t\nLIMIT 18446744073709551615 OFFSET 7\n"));
    }

    [Test]
    public void GetSql_WithoutPaging_WritesNoLimit() =>
        Assert.That(Lines(new QueryBreakdown("id", "t").GetSql(includeSetupFinish: false)), Is.EqualTo("SELECT \n     id\nFROM \n     t\n"));

    [TestCase("SELECT id FROM t LIMIT 5, 10")]
    [TestCase("SELECT id FROM t ORDER BY id LIMIT 10 OFFSET 5")]
    [TestCase("SELECT id FROM t LIMIT 18446744073709551615 OFFSET 5")]
    public void GetSql_ParsesBackToTheSamePaging(string sql)
    {
        var query = QueryBreakdown.Parse(sql);
        var again = QueryBreakdown.Parse(query.GetSql());

        Assert.Multiple(() =>
        {
            Assert.That(again.SelectClause.Clause, Is.EqualTo(query.SelectClause.Clause));
            Assert.That(again.FromClause.Clause, Is.EqualTo(query.FromClause.Clause));
            Assert.That(again.OrderByClause.Clause ?? string.Empty, Is.EqualTo(query.OrderByClause.Clause ?? string.Empty));
            Assert.That(again.OffsetClause.Clause, Is.EqualTo(query.OffsetClause.Clause));
            Assert.That(again.FetchClause.Clause ?? string.Empty, Is.EqualTo(query.FetchClause.Clause ?? string.Empty));
        });
    }

    [Test]
    public void Parse_Parameters_AreListedInOrder_EachPlaceholderAsOftenAsItIsThere()
    {
        var query = QueryBreakdown.Parse(
            "SELECT id FROM t WHERE a = ? AND b = @dept AND c = ? AND d = @dept AND e = @@version AND f = '?' LIMIT ?");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { "?", "@dept", "?", "?" }));
            Assert.That(query.Parameters.Keys, Is.EquivalentTo(new[] { "?", "@dept" }));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = ? AND b = @dept AND c = ? AND d = @dept AND e = @@version AND f = '?'"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("?"));
        });
    }

    [Test]
    public void Parse_ParametersInComments_AreLeftOut() =>
        Assert.That(Names(QueryBreakdown.Parse("SELECT id FROM t # @hidden ?\nWHERE a = @shown")), Is.EqualTo(new[] { "@shown" }));

    [Test]
    public void AddParameter_GivesAParsedParameterItsValue()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE dept = @dept");

        query.AddParameter("dept", 3);

        Assert.Multiple(() =>
        {
            Assert.That(query.ParameterList.Single().Name, Is.EqualTo("@dept"));
            Assert.That(query.ParameterList.Single().Value, Is.EqualTo(3));
            Assert.That(query.Parameters["@dept"], Is.EqualTo(3));
        });
    }

    [Test]
    public void Parse_BacktickNames_AreNamesNotKeywords()
    {
        var query = QueryBreakdown.Parse("SELECT `from`, `order id`, `a``b` FROM `my db`.`select` WHERE `where` = 'FROM' ORDER BY `order id`");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("`from`, `order id`, `a``b`"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("`my db`.`select`"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("`where` = 'FROM'"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("`order id`"));
        });
    }

    [Test]
    public void Parse_StringsWithEscapes_StayInTheirClauses()
    {
        var query = QueryBreakdown.Parse("SELECT 'it\\'s FROM', \"say \"\"WHERE\"\"\" FROM t WHERE a = 'x'");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("'it\\'s FROM', \"say \"\"WHERE\"\"\""));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 'x'"));
        });
    }

    [Test]
    public void Parse_Comments_GoToTheClauseComment()
    {
        var query = QueryBreakdown.Parse("SELECT id, # the key\nname /* shown */ FROM t -- trailing\nWHERE a = 1");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id, \nname"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("# the key\n/* shown */"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.FromClause.Comment, Is.EqualTo("-- trailing"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 1"));
        });
    }

    [Test]
    public void Parse_VersionComment_IsKeptAsText()
    {
        var query = QueryBreakdown.Parse("SELECT /*!40001 SQL_NO_CACHE */ id FROM t");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("/*!40001 SQL_NO_CACHE */ id"));
            Assert.That(query.SelectClause.Comment, Is.Null);
        });
    }

    [Test]
    public void Parse_DashesWithoutASpace_AreNotAComment() =>
        Assert.That(QueryBreakdown.Parse("SELECT a--1 FROM t").SelectClause.Clause, Is.EqualTo("a--1"));

    [Test]
    public void Parse_FromDual() =>
        Assert.That(QueryBreakdown.Parse("SELECT 1 + 1 FROM DUAL").FromClause.Clause, Is.EqualTo("DUAL"));

    [Test]
    public void Parse_WithoutFrom()
    {
        var query = QueryBreakdown.Parse("SELECT NOW(), 'x'");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("NOW(), 'x'"));
            Assert.That(query.IsUsingFromClause, Is.False);
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Is.EqualTo("SELECT \n     NOW(), 'x'\n"));
        });
    }

    [Test]
    public void Parse_SelectModifiers_StayInTheSelectClause() =>
        Assert.That(QueryBreakdown.Parse("SELECT SQL_CALC_FOUND_ROWS DISTINCT STRAIGHT_JOIN id FROM t").SelectClause.Clause,
            Is.EqualTo("SQL_CALC_FOUND_ROWS DISTINCT STRAIGHT_JOIN id"));

    [Test]
    public void Parse_With_KeepsTheCte_AndPagesTheMainQuery()
    {
        var query = QueryBreakdown.Parse(
            "WITH recent AS (SELECT id FROM orders WHERE created > NOW() - INTERVAL 7 DAY) SELECT id FROM recent LIMIT 3");

        Assert.Multiple(() =>
        {
            Assert.That(query.IsUsingWithClause, Is.True);
            Assert.That(query.GetWithClauseValue(), Is.EqualTo("recent AS (SELECT id FROM orders WHERE created > NOW() - INTERVAL 7 DAY)"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("recent"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("3"));
        });
    }

    [Test]
    public void Parse_WithRecursive_KeepsRecursiveInTheCteText()
    {
        var query = QueryBreakdown.Parse("WITH RECURSIVE seq (n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM seq WHERE n < 5) SELECT n FROM seq");

        Assert.Multiple(() =>
        {
            Assert.That(query.GetWithClauseValue(), Is.EqualTo("RECURSIVE seq (n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM seq WHERE n < 5)"));
            Assert.That(query.SelectClause.Clause, Is.EqualTo("n"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("seq"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Is.EqualTo(
                "WITH \n     RECURSIVE seq (n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM seq WHERE n < 5)\nSELECT \n     n\nFROM \n     seq\n"));
        });
    }

    [TestCase("UNION")]
    [TestCase("INTERSECT")]
    [TestCase("EXCEPT")]
    public void Parse_SetOperation_ClausesAfterItAreTheOtherQuerys(string operation)
    {
        // #219: and the LIMIT after the last query is the whole query's.
        var query = QueryBreakdown.Parse($"SELECT a FROM t GROUP BY a {operation} SELECT b FROM u WHERE b > 1 LIMIT 5");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo($"{operation} SELECT b FROM u WHERE b > 1"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith(
                $"GROUP BY \n     a\n{operation} SELECT b FROM u WHERE b > 1\nLIMIT 5\n"));
        });
    }

    [Test]
    public void GetSql_CteAddedInCode_IsWrittenByTheBase()
    {
        var query = new QueryBreakdown("id", "recent");
        query.AddWithClause("recent", QueryBreakdown.Parse("SELECT id FROM orders LIMIT 3"));

        Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Is.EqualTo(
            "WITH\n     recent AS (\n          SELECT\n               id\n          FROM\n               orders\n          LIMIT 3\n     )\n"
            + "SELECT \n     id\nFROM \n     recent\n"));
    }

    [Test]
    public void Parse_WindowFunction_KeepsItsOrderByInTheSelect()
    {
        var query = QueryBreakdown.Parse(
            "SELECT id, ROW_NUMBER() OVER (PARTITION BY dept ORDER BY salary DESC) AS rn FROM emp ORDER BY rn LIMIT 10");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("id, ROW_NUMBER() OVER (PARTITION BY dept ORDER BY salary DESC) AS rn"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("emp"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("rn"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("10"));
        });
    }

    [Test]
    public void TryParse_WithWithoutATopLevelSelect_Fails()
    {
        var parsed = QueryBreakdown.TryParse("WITH x AS (SELECT 1)", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("No SELECT clause found."));
        });
    }

    [Test]
    public void TryParse_ClausesOutOfOrder_FailsWithTheError()
    {
        // The FROM after WHERE can't be read, and the error is caught.
        var parsed = QueryBreakdown.TryParse("SELECT 1 WHERE a = 1 FROM t", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.StartWith("Unexpected error during parsing: "));
        });
    }
}
