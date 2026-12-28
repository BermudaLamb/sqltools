using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.Statements.Oracle;
using OracleCollection = SqlTools.Breakdowns.Oracle.QueryBreakdownCollection;
using OracleExpressionFactory = SqlTools.Oracle.ExpressionFactory.ExpressionFactory;
using OracleQuery = SqlTools.Breakdowns.Oracle.QueryBreakdown;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: building Oracle queries in code, the collection's analysis, and the reader's and parser's edge cases.
/// </summary>
[TestFixture]
public class BuildAndAnalysisTests
{
    private static GenericColumnExpression Column(string name) => new(name, "EMPLOYEES");

    [Test]
    public void Constructor_SetsEachClause()
    {
        var query = new OracleQuery("id, name", "employees", "dept = :dept", "name");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Does.Contain("name"));
            Assert.That(query.FromClause.Clause, Does.Contain("employees"));
            Assert.That(query.WhereClause.Clause, Does.Contain(":dept"));
            Assert.That(query.OrderByClause.Clause, Does.Contain("name"));
        });
    }

    [Test]
    public void Constructor_EmptyWhereAndOrderBy_LeavesThemEmpty()
    {
        var query = new OracleQuery("id", "employees", "", "");

        Assert.Multiple(() =>
        {
            Assert.That(query.WhereClause.Clause, Is.Null.Or.Empty);
            Assert.That(query.OrderByClause.Clause, Is.Null.Or.Empty);
        });
    }

    [Test]
    public void AddParameter_KeysItAsABindParameter()
    {
        var query = new OracleQuery("id", "employees");

        query.AddParameter("@dept", 10);

        Assert.Multiple(() =>
        {
            Assert.That(query.Parameters[":dept"], Is.EqualTo(10));
            Assert.That(query.Parameters.ContainsKey("@:dept"), Is.False);
        });
    }

    [Test]
    public void AddParameter_BlankName_Throws() =>
        Assert.That(() => new OracleQuery().AddParameter(" ", 1), Throws.InstanceOf<ArgumentException>());

    [Test]
    public void AddExpressions_WriteOracleQuotingAndJoinComments()
    {
        var query = new OracleQuery();

        query.AddSelectExpression(Column("ID"), "first");
        query.AddSelectExpression(Column("NAME"), "second");
        query.AddGroupByExpression(Column("DEPT"));
        query.AddOrderByExpression(Column("NAME"), "by name");
        query.AddHavingExpression(new EqualToExpression(Column("DEPT"), new ParameterExpression("dept")));

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("\"EMPLOYEES\".\"ID\", \"EMPLOYEES\".\"NAME\""));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("first second"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("\"EMPLOYEES\".\"DEPT\""));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("\"EMPLOYEES\".\"NAME\""));
            Assert.That(query.HavingClause.Clause, Does.Contain("\"EMPLOYEES\".\"DEPT\" = :dept"));
        });
    }

    [Test]
    public void AddSelectExpression_Null_Throws() =>
        Assert.That(() => new OracleQuery().AddSelectExpression(null!), Throws.ArgumentNullException);

    [TestCase(null)]
    [TestCase("  ")]
    public void Parse_Blank_Throws(string? sql) =>
        Assert.That(() => OracleQuery.Parse(sql!), Throws.ArgumentNullException);

    [Test]
    public void Parse_NotASelect_ThrowsFormatException() =>
        Assert.That(() => OracleQuery.Parse("UPDATE t SET a = 1"), Throws.InstanceOf<FormatException>());

    [Test]
    public void TryParse_Blank_Fails()
    {
        var parsed = OracleQuery.TryParse(" ", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.Not.Empty);
        });
    }

    [TestCase("INSERT INTO t (a) VALUES (1)")]
    [TestCase("UPDATE t SET a = 1")]
    [TestCase("DELETE FROM t")]
    [TestCase("CALL p(1)")]
    public void DmlAndCallParse_Blank_Throws(string kind)
    {
        TestDelegate parse = kind[0] switch
        {
            'I' => () => Breakdowns.Oracle.InsertBreakdown.Parse(" "),
            'U' => () => Breakdowns.Oracle.UpdateBreakdown.Parse(" "),
            'D' => () => Breakdowns.Oracle.DeleteBreakdown.Parse(" "),
            _ => () => Breakdowns.Oracle.ProcedureBreakdown.Parse(" "),
        };

        Assert.That(parse, Throws.ArgumentNullException);
    }

    [Test]
    public void DmlAndCallParse_WrongStatement_ThrowsFormatException()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => Breakdowns.Oracle.InsertBreakdown.Parse("SELECT 1 FROM dual"), Throws.InstanceOf<FormatException>());
            Assert.That(() => Breakdowns.Oracle.UpdateBreakdown.Parse("SELECT 1 FROM dual"), Throws.InstanceOf<FormatException>());
            Assert.That(() => Breakdowns.Oracle.DeleteBreakdown.Parse("SELECT 1 FROM dual"), Throws.InstanceOf<FormatException>());
            Assert.That(() => Breakdowns.Oracle.ProcedureBreakdown.Parse("SELECT 1 FROM dual"), Throws.InstanceOf<FormatException>());
        });
    }

    [Test]
    public void DmlAndCallTryParse_TwoArgumentOverloads_Parse()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Breakdowns.Oracle.InsertBreakdown.TryParse("INSERT INTO t (a) VALUES (:a)", out _), Is.True);
            Assert.That(Breakdowns.Oracle.UpdateBreakdown.TryParse("UPDATE t SET a = :a", out _), Is.True);
            Assert.That(Breakdowns.Oracle.DeleteBreakdown.TryParse("DELETE t WHERE a = :a", out _), Is.True);
            Assert.That(Breakdowns.Oracle.ProcedureBreakdown.TryParse("EXEC p", out _), Is.True);
        });
    }

    [Test]
    public void Collection_FromBreakdowns_HoldsThem()
    {
        var collection = new OracleCollection(new ISqlBreakdown[] { OracleQuery.Parse("SELECT 1 FROM dual") });

        Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
    }

    [Test]
    public void Collection_FromNull_IsEmpty() =>
        Assert.That(new OracleCollection(null!).QueryBreakdowns, Is.Empty);

    [Test]
    public void Collection_Analysis_CoversEveryQuery()
    {
        var collection = new OracleCollection();
        collection.ParseScript(string.Join("\n",
            "SELECT id, name FROM employees WHERE dept = :dept;",
            "SELECT id FROM departments WHERE id = :dept;",
            "UPDATE employees SET name = 'x' WHERE id = 1;"));
        IQueryBreakdownCollectionView view = collection;

        Assert.Multiple(() =>
        {
            Assert.That(collection.GetQuerySummaries().Count(), Is.EqualTo(2));
            Assert.That(collection.GetTotalSelectedColumns(), Is.GreaterThan(0));
            Assert.That(collection.GetUniqueTableReferences(), Is.Not.Empty);
            Assert.That(collection.GetParameterUsageReport().Select(usage => usage.ParameterName), Has.Some.Matches<string>(name => name.Contains("dept", StringComparison.Ordinal)));
            Assert.That(view.QueryCount, Is.EqualTo(2));
            Assert.That(view.UniqueParameterCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(view.TotalSelectedColumns, Is.EqualTo(collection.GetTotalSelectedColumns()));
            Assert.That(view.UniqueTableCount, Is.EqualTo(collection.GetUniqueTableReferences().Count()));
            Assert.That(view.QueriesForReport, Has.Count.EqualTo(2));
            Assert.That(view.ParameterUsageRecords.Count(), Is.EqualTo(collection.GetParameterUsageReport().Count()));
        });
    }

    [Test]
    public void Reader_ReadsComparisonOperators()
    {
        var reader = new StatementReader("e.a != 1 AND b >= 2 AND c <= 3 AND d > 4 AND f < 5");
        var values = new List<string>();
        while (reader.Read())
        {
            values.Add(reader.TokenValue);
        }

        Assert.That(values, Is.SupersetOf(new[] { "!=", ">=", "<=", ">", "<" }));
    }

    [TestCase("\"unclosed")]
    [TestCase("'unclosed")]
    [TestCase("a = : b")]
    public void Reader_BadSyntax_Throws(string sql)
    {
        var reader = new StatementReader(sql);

        Assert.That(() => { while (reader.Read()) { } }, Throws.InstanceOf<InvalidSyntaxException>());
    }

    [Test]
    public void ExpressionParser_ReadsOtherFactorsAsUsual() =>
        Assert.That(new StatementExpressionParser().Parse("1"), Is.Not.InstanceOf<ParameterLiteralExpression>());

    [Test]
    public void ExpressionParser_ColumnTokens()
    {
        var parser = new ParserProbe();

        Assert.Multiple(() =>
        {
            Assert.That(parser.Id("12_REVENUE"), Is.EqualTo(12));
            Assert.That(parser.Id("REVENUE"), Is.GreaterThanOrEqualTo(0));
            Assert.That(parser.Name("revenue"), Is.EqualTo("REVENUE"));
        });
    }

    [Test]
    public void ExpressionFactory_CanBeDerived()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new FactoryProbe(), Is.InstanceOf<OracleExpressionFactory>());
            Assert.That(new FactoryProbe(TimeProvider.System), Is.InstanceOf<OracleExpressionFactory>());
        });
    }

    private sealed class ParserProbe : StatementExpressionParser
    {
        public int Id(string token) => GetColumnIdFromToken(token);

        public string Name(string token) => GetDefaultColumnName(token);
    }

    private sealed class FactoryProbe : OracleExpressionFactory
    {
        public FactoryProbe()
        {
        }

        public FactoryProbe(TimeProvider timeProvider) : base(timeProvider)
        {
        }

        protected override RegisteredTableColumnExpression GetColumnExpression(int dataColumnId) =>
            throw new NotSupportedException();

        protected override DateTime GetCurrentFiscalYearStart() => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }
}
