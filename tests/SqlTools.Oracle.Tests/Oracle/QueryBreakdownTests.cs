using SqlTools.Breakdowns.Oracle;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: Oracle SELECT breakdowns.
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

    [Test]
    public void Parse_LeavesOutTheClosingSemicolon() =>
        Assert.That(QueryBreakdown.Parse("SELECT id FROM employees;").FromClause.Clause, Is.EqualTo("employees"));

    [Test]
    public void Parse_FromDual()
    {
        var query = QueryBreakdown.Parse("SELECT SYSDATE, USER FROM DUAL");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("SYSDATE, USER"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("DUAL"));
        });
    }

    [Test]
    public void Parse_QuotedIdentifiers_AreNamesNotKeywords()
    {
        // "select" is a column, not the SELECT keyword.
        var query = QueryBreakdown.Parse("SELECT \"Employee Id\", \"select\" FROM \"HR\".\"Employees\" WHERE \"Status\" = 'ACTIVE'");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("\"Employee Id\", \"select\""));
            Assert.That(query.FromClause.Clause, Is.EqualTo("\"HR\".\"Employees\""));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("\"Status\" = 'ACTIVE'"));
        });
    }

    [Test]
    public void Parse_DoubledQuotesAndConcatenation_StayInTheirClauses()
    {
        var query = QueryBreakdown.Parse(
            "SELECT first_name || ' ' || last_name AS full_name, 'O''Brien' AS sample FROM employees WHERE note = 'it''s FROM here'");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("first_name || ' ' || last_name AS full_name, 'O''Brien' AS sample"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("note = 'it''s FROM here'"));
        });
    }

    [Test]
    public void Parse_Comments_GoToTheClauseComment()
    {
        var query = QueryBreakdown.Parse("SELECT id, -- the key\nname /* shown */ FROM employees");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Does.Not.Contain("--").And.Not.Contain("/*"));
            Assert.That(query.SelectClause.Comment, Does.Contain("the key").And.Contain("shown"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("employees"));
        });
    }

    [Test]
    public void Parse_ListsBindParameters_ButNotTextInStrings()
    {
        var query = QueryBreakdown.Parse(
            "SELECT id FROM employees WHERE dept_id = :dept AND hired > :1 AND shift_start = '10:30' AND note = ':not_a_bind'");

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EquivalentTo(new[] { ":dept", ":1" }));
            Assert.That(query.Parameters.Keys, Is.EquivalentTo(new[] { ":dept", ":1" }));
        });
    }

    [Test]
    public void AddParameter_KeepsTheBindParameterName()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM employees WHERE dept_id = :dept");

        query.AddParameter("dept", 10);

        Assert.Multiple(() =>
        {
            Assert.That(Names(query), Is.EqualTo(new[] { ":dept" }));
            Assert.That(query.ParameterList.Single().Value, Is.EqualTo(10));
            Assert.That(query.Parameters[":dept"], Is.EqualTo(10));
            Assert.That(query.Parameters.ContainsKey("@:dept"), Is.False);
        });
    }

    [Test]
    public void Parse_Rownum_IsJustAColumn()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM employees WHERE ROWNUM <= 10");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo("ROWNUM <= 10"));
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [Test]
    public void Parse_OffsetAndFetch_AreTheirOwnClauses_AndRoundTrip()
    {
        var query = QueryBreakdown.Parse("SELECT id, name FROM employees ORDER BY name OFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY");
        var sql = query.GetSql();
        var again = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(query.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(Lines(sql), Does.Contain("ORDER BY \n     name\nOFFSET 10 ROWS FETCH NEXT 5 ROWS ONLY\n"));
            Assert.That(again.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(again.OffsetClause.Clause, Is.EqualTo("10"));
            Assert.That(again.FetchClause.Clause, Is.EqualTo("5"));
        });
    }

    [Test]
    public void Parse_FetchWithoutOffsetOrOrderBy_IsWrittenAlone()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM employees FETCH FIRST 5 ROWS ONLY");
        var sql = Lines(query.GetSql());

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("employees"));
            Assert.That(query.IsUsingOrderByClause, Is.False);
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(sql, Does.Contain("FROM \n     employees\nFETCH NEXT 5 ROWS ONLY\n"));
            Assert.That(sql, Does.Not.Contain("ORDER BY"));
            Assert.That(sql, Does.Not.Contain("OFFSET"));
        });
    }

    [Test]
    public void GetSql_Fetch_AddsNeitherOrderByNorOffset()
    {
        var query = new QueryBreakdown("id", "employees");
        query.FetchClause.Clause = "3";

        var sql = Lines(query.GetSql());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("FROM \n     employees\nFETCH NEXT 3 ROWS ONLY\n"));
            Assert.That(sql, Does.Not.Contain("ORDER BY"));
            Assert.That(sql, Does.Not.Contain("OFFSET"));
        });
    }

    [TestCase("SELECT id FROM t ORDER BY id OFFSET 20 ROWS", "20", null)]
    [TestCase("SELECT id FROM t ORDER BY id FETCH FIRST 1 ROW ONLY", null, "1")]
    [TestCase("SELECT id FROM t ORDER BY id OFFSET :skip ROWS FETCH NEXT :take ROWS ONLY", ":skip", ":take")]
    public void Parse_PagingForms(string sql, string? offset, string? fetch)
    {
        var query = QueryBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("id"));
            Assert.That(query.IsUsingOffsetClause ? query.OffsetClause.Clause : null, Is.EqualTo(offset));
            Assert.That(query.IsUsingFetchClause ? query.FetchClause.Clause : null, Is.EqualTo(fetch));
        });
    }

    [Test]
    public void Parse_PagingBindParameters_AreListed() =>
        Assert.That(
            Names(QueryBreakdown.Parse("SELECT id FROM t ORDER BY id OFFSET :skip ROWS FETCH NEXT :take ROWS ONLY")),
            Is.EquivalentTo(new[] { ":skip", ":take" }));

    [Test]
    public void Parse_ColumnsNamedLikePagingKeywords_StayPut()
    {
        var query = QueryBreakdown.Parse("SELECT offset, fetch, rownum FROM t ORDER BY offset DESC");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("offset, fetch, rownum"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("offset DESC"));
            Assert.That(query.IsUsingOffsetClause, Is.False);
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [Test]
    public void Parse_With_KeepsTheCte_AndPagesTheMainQuery()
    {
        var query = QueryBreakdown.Parse(
            "WITH recent AS (SELECT id FROM orders WHERE created > SYSDATE - 7) SELECT id FROM recent FETCH FIRST 3 ROWS ONLY");

        Assert.Multiple(() =>
        {
            Assert.That(query.GetWithClauseValue(), Is.EqualTo("recent AS (SELECT id FROM orders WHERE created > SYSDATE - 7)"));
            Assert.That(query.FromClause.Clause, Is.EqualTo("recent"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("3"));
        });
    }

    [Test]
    public void TryParse_NotASelect_Fails()
    {
        var parsed = QueryBreakdown.TryParse("UPDATE t SET a = 1", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.Not.Empty);
        });
    }

    [TestCase("MINUS")]
    [TestCase("UNION ALL")]
    [TestCase("INTERSECT")]
    public void Parse_SetOperation_ClausesAfterItAreTheOtherQuerys(string operation)
    {
        // #219: MINUS is Oracle's EXCEPT.
        var query = QueryBreakdown.Parse($"SELECT a FROM t GROUP BY a {operation} SELECT b FROM u WHERE b > 1 ORDER BY a FETCH FIRST 5 ROWS ONLY");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.IsUsingWhereClause, Is.False);
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.SetOperationClause.Clause, Is.EqualTo($"{operation} SELECT b FROM u WHERE b > 1"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("a"));
            Assert.That(query.FetchClause.Clause, Is.EqualTo("5"));
            Assert.That(Lines(query.GetSql(includeSetupFinish: false)), Does.EndWith(
                $"GROUP BY \n     a\n{operation} SELECT b FROM u WHERE b > 1\nORDER BY \n     a\nFETCH NEXT 5 ROWS ONLY\n"));
        });
    }

    [Test]
    public void AddWhereExpression_WritesOracleQuotingAndBindParameters()
    {
        var query = new QueryBreakdown("id", "employees");

        query.AddWhereExpression(new EqualToExpression(
            new GenericColumnExpression("STATUS", "EMPLOYEES"),
            new ParameterExpression("status")));

        Assert.That(query.WhereClause.Clause, Is.EqualTo("\"EMPLOYEES\".\"STATUS\" = :status"));
    }
}
