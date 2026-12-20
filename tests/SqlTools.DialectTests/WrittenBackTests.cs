using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.DialectTests;

/// <summary>
/// A parsed statement is written back with its strings as they were, its comments apart, and a semicolon after each
/// statement when there's another (#230).
/// </summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class WrittenBackTests<TDialect> : DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    /// <summary>The dialect's own strings over several lines.</summary>
    public static IEnumerable<string> LongStrings => Dialect.LongStrings;

    [TestCase("'x\ny'")]
    [TestCase("'x  \n   y'")]
    [TestCase("'x\r\n\r\n  y'")]
    [TestCaseSource(nameof(LongStrings))]
    public void GetSql_StringOverSeveralLines_IsWrittenAsItWas(string value)
    {
        var query = Dialect.Parse($"WITH c AS (\n  SELECT {value} AS v\n  FROM t\n)\nSELECT id,\n  {value} AS w\nFROM c\nWHERE a = {value}\n  AND b = 1");

        Assert.That(query.GetSql().Split(value), Has.Length.EqualTo(4), query.GetSql());
    }

    /// <summary>The dialect's strings with marks of their own.</summary>
    public static IEnumerable<string> PrefixedStrings => Dialect.PrefixedStrings;

    /// <summary>
    /// Strings with a backslash before a quote: escaped where the dialect has backslash escapes, text where it
    /// doesn't (#271).
    /// </summary>
    public static IEnumerable<string> BackslashStrings => Dialect.BackslashEscapes
        ? ["'it\\'s (FROM, x -- y'", "'C:\\\\'", "'C:\\\\' || 'it\\'s'"]
        : ["'C:\\'", "'C:\\' || 'D:\\'"];

    [TestCase("'it''s (FROM, x -- y'")]
    [TestCaseSource(nameof(PrefixedStrings))]
    [TestCaseSource(nameof(BackslashStrings))]
    public void Parse_StringWithAnApostropheABracketAndAKeyword_IsReadWhole(string value)
    {
        var query = Dialect.Parse($"WITH c AS (SELECT {value} AS v FROM t WHERE x = {value}) SELECT id, {value} AS w FROM c WHERE a = {value} GROUP BY id HAVING MAX(b) = {value} ORDER BY id");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo($"id, {value} AS w"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("c"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo($"a = {value}"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo($"MAX(b) = {value}"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.GetSql().Split(value), Has.Length.EqualTo(6), query.GetSql());
        }
    }

    [Test]
    public void Parse_CommentAfterAStringEndingInABackslash_IsAComment()
    {
        // #271: 'C:\\' with backslash escapes, 'C:\' without; either way the quote after the backslash ends it.
        var value = Dialect.BackslashEscapes ? "'C:\\\\'" : "'C:\\'";
        var query = Dialect.Parse($"SELECT {value} AS p FROM t -- it's here\nWHERE a = 1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo($"{value} AS p"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a = 1"));
            Assert.That(query.GetSql(), Does.Contain("-- it's here"));
        }
    }

    [TestCase("-- one\n", "/* two\nthree */", TestName = "{m}(line, then block)")]
    [TestCase("-- one\n", "-- two\n", TestName = "{m}(line, then line)")]
    [TestCase("/* one */", "-- two\n", TestName = "{m}(block, then line)")]
    public void GetSql_TwoComments_StayApart(string first, string second)
    {
        var query = Dialect.Parse($"SELECT id FROM t WHERE {first} a = 1 {second} AND b = 2");
        var again = Dialect.Parse(query.GetSql());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(again.WhereClause.Clause, Does.Contain("a = 1").And.Contain("AND b = 2").And.Not.Contain("three"));
            Assert.That(again.WhereClause.Comment, Is.EqualTo(query.WhereClause.Comment).IgnoreWhiteSpace);
            Assert.That(query.GetSql(), Does.Not.Contain("one /*").And.Not.Contain("one --"));
        }
    }

    [TestCase("-- by month")]
    [TestCase("/* by month */")]
    [TestCase("-- SELECT the rows; WITH care\n/* by\nmonth */")]
    public void Parse_CommentAboveTheQuery_IsWrittenBackAboveIt(string comment)
    {
        // #257: above a WITH it hid the CTEs too.
        foreach (var sql in new[] { "SELECT id FROM t WHERE a = 1", "WITH c AS (SELECT id FROM t) SELECT id FROM c" })
        {
            var query = Dialect.Parse($"{comment}\n{sql}");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(query.Comment, Is.EqualTo(comment));
                Assert.That(query.SelectClause.Comment, Is.Null.Or.Empty);
                Assert.That(query.GetSql().ReplaceLineEndings("\n").Trim(), Does.StartWith($"{comment}\n"));
                Assert.That(OneLine(query.GetSql()), Is.EqualTo(OneLine($"{comment} {sql}")));
                Assert.That(Dialect.Parse(query.GetSql()).Comment, Is.EqualTo(comment));
                Assert.That(((QueryBreakdown)query.Clone()).Comment, Is.EqualTo(comment));
            }
        }
    }

    [TestCase("UNION ALL SELECT b FROM u WHERE b > 1")]
    [TestCase("UNION ALL SELECT b FROM u WHERE b > 1 UNION ALL SELECT c FROM v GROUP BY c")]
    public void Parse_UnionAll_ClausesAfterItAreTheOtherQueries(string operation)
    {
        // #219: the WHERE after a UNION was the first query's, and a GROUP BY before one stopped it being read.
        var sql = $"SELECT a FROM t GROUP BY a {operation} ORDER BY a";
        var query = Dialect.Parse(sql);
        var clone = (QueryBreakdown)query.Clone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("a"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo(operation));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(sql));
            Assert.That(clone.SetOperationClause.Clause, Is.EqualTo(operation));
            Assert.That(clone.SetOperationClause, Is.Not.SameAs(query.SetOperationClause));
        }
    }

    [Test]
    public void Parse_UnionAllWithAWhereOnEachSide_KeepsEachWhereWithItsQuery()
    {
        // #219: the second WHERE was taken for the first query's, and FROM ran on into the UNION.
        const string sql = "SELECT a FROM t WHERE a > 0 UNION ALL SELECT b FROM u WHERE b > 1";
        var query = Dialect.Parse(sql);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("a > 0"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo("UNION ALL SELECT b FROM u WHERE b > 1"));
            Assert.That(query.IsUsingOrderByClause, Is.False);
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(sql));
        }
    }

    [Test]
    public void GetSql_NoCommentAboveTheQuery_WritesNone()
        => Assert.That(OneLine(Dialect.Parse("SELECT id FROM t").GetSql()), Is.EqualTo("SELECT id FROM t"));
    [TestCase("a, b", 2)]
    [TestCase("a x JOIN b y ON y.id = x.id LEFT JOIN c ON c.id = y.id", 3)]
    [TestCase("a x JOIN a y ON y.id = x.id", 1)]
    public void GetTableNames_JoinsAndLists_EachTableOnce(string from, int count)
        => Assert.That(Dialect.Parse($"SELECT x.id FROM {from} WHERE 1 = 1").GetTableNames(), Has.Count.EqualTo(count));

    [Test]
    public void GetSql_DropAfterTheQuery_EachStatementEndsWithASemicolon()
    {
        var query = Dialect.Parse("SELECT id FROM t; DROP TABLE t; DROP TABLE u;");

        Assert.That(OneLine(query.GetSql()), Is.EqualTo("SELECT id FROM t; DROP TABLE t; DROP TABLE u;"));
    }

    [Test]
    public void GetSql_WindowsLineBreaks_WrittenAsUnixLineBreaksAre()
    {
        const string sql = "SELECT c.id,\n       c.name,\n       COUNT(o.id) AS orders\nFROM customers c\nINNER JOIN orders o ON o.customer_id = c.id\nWHERE c.active = 1\n  AND o.total > 10\nGROUP BY c.id, c.name";

        var unix = Dialect.Parse(sql).GetSql().Replace("\r\n", "\n");
        var windows = Dialect.Parse(sql.Replace("\n", "\r\n")).GetSql().Replace("\r\n", "\n");

        Assert.That(windows, Is.EqualTo(unix));
    }

    [Test]
    public void Parse_Ctes_AreListedAndWrittenOnce()
    {
        // #226: they were kept as text only, so the list was empty.
        const string Sql = "WITH a (x, y) AS (SELECT id, 'b, c' FROM t), b AS (SELECT x FROM a WHERE x IN (1, 2)) SELECT x FROM b";
        var query = Dialect.Parse(Sql);
        var ctes = query.WithClauses;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ctes.Select(cte => cte.TableName), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(ctes[0].ColumnList, Is.EqualTo(new[] { "x", "y" }));
            Assert.That(ctes[1].ColumnList, Is.Null);
            Assert.That(ctes[1].Clause, Is.EqualTo("SELECT x FROM a WHERE x IN (1, 2)"));
            Assert.That(((QueryBreakdown)ctes[1].Query!).WhereClause.Clause, Is.EqualTo("x IN (1, 2)"));
            Assert.That(ctes.Select(cte => cte.IsRecursive), Has.All.False);
            Assert.That(query.AddedWithClauses, Is.Empty);
            Assert.That(OneLine(query.GetSql()), Is.EqualTo(Sql));
        }
    }

    [Test]
    public void Parse_CteThatReadsItself_IsRecursive()
    {
        var query = Dialect.Parse("WITH a (n) AS (SELECT 1 FROM t UNION ALL SELECT n + 1 FROM a WHERE n < 5) SELECT n FROM a");
        var cte = query.WithClauses.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cte.IsRecursive, Is.True);
            Assert.That(OneLine(cte.Query!.GetSql()), Is.EqualTo("SELECT 1 FROM t"));
            Assert.That(((QueryBreakdown)cte.RecursiveQuery!).WhereClause.Clause, Is.EqualTo("n < 5"));
        }
    }

    [Test]
    public void WithClauses_CteAddedInCode_ComesAfterTheParsedOnes()
    {
        var query = Dialect.Parse("WITH a AS (SELECT id FROM t) SELECT id FROM a");
        query.AddWithClause("b", SelectIdFromT());
        var clone = (QueryBreakdown)query.Clone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WithClauses.Select(cte => cte.TableName), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(clone.WithClauses.Select(cte => cte.TableName), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(clone.WithClauses[0], Is.Not.SameAs(query.WithClauses[0]));
        }
    }

    [Test]
    public void GetSql_NothingAfterTheQuery_AddsNoSemicolon()
        => Assert.That(Dialect.Parse("SELECT id FROM t").GetSql(), Does.Not.Contain(";"));
}
