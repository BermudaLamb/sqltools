using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional.Comparisons;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using SqlTools.Statements.MySql;
using MySqlCollection = SqlTools.Breakdowns.MySql.QueryBreakdownCollection;
using MySqlExpressionFactory = SqlTools.MySql.ExpressionFactory.ExpressionFactory;
using MySqlQuery = SqlTools.Breakdowns.MySql.QueryBreakdown;
using StatementBreakdown = SqlTools.Breakdowns.MySql.StatementBreakdown;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: building MySQL queries in code, one statement by its kind, the collection's analysis, and the parsers' edge cases.
/// </summary>
[TestFixture]
public class BuildAndAnalysisTests
{
    private static GenericColumnExpression Column(string name) => new(name, "emp");

    [Test]
    public void Constructors_SetEachClause_AndTakeOutComments()
    {
        var two = new MySqlQuery("id, name # key", "t");
        var three = new MySqlQuery("id", "t", "a = @a");
        var four = new MySqlQuery("id", "t", "a = @a", "name");

        Assert.Multiple(() =>
        {
            Assert.That(two.SelectClause.Clause, Is.EqualTo("id, name"));
            Assert.That(two.SelectClause.Comment, Is.EqualTo("# key"));
            Assert.That(two.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(two.WhereClause.Clause, Is.Null.Or.Empty);
            Assert.That(three.WhereClause.Clause, Is.EqualTo("a = @a"));
            Assert.That(three.OrderByClause.Clause, Is.Null.Or.Empty);
            Assert.That(four.OrderByClause.Clause, Is.EqualTo("name"));
            Assert.That(new MySqlQuery().SelectClause.Clause, Is.Null.Or.Empty);
        });
    }

    [TestCase("dept")]
    [TestCase("@dept")]
    [TestCase(":dept")]
    public void AddParameter_KeysItAsAUserVariable(string name)
    {
        var query = new MySqlQuery("id", "t");

        query.AddParameter(name, 10);

        Assert.That(query.Parameters["@dept"], Is.EqualTo(10));
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void AddParameter_BlankName_Throws(string? name) =>
        Assert.That(() => new MySqlQuery().AddParameter(name!, 1), Throws.InstanceOf<ArgumentException>());

    [Test]
    public void AddExpressions_WriteMySqlQuotingAndJoinComments()
    {
        var query = new MySqlQuery();

        query.AddSelectExpression(Column("id"), "first");
        query.AddSelectExpression(Column("name"), "second");
        query.AddGroupByExpression(Column("dept"));
        query.AddOrderByExpression(Column("name"), "by name");
        query.AddHavingExpression(new EqualToExpression(Column("dept"), new ParameterExpression("dept")));
        query.AddWhereExpression(new EqualToExpression(Column("active"), new BooleanLiteralExpression(true)));
        query.AddWhereExpression(new EqualToExpression(Column("id"), new ParameterExpression("id")), "or this", "or");

        Assert.Multiple(() =>
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo("`emp`.`id`, `emp`.`name`"));
            Assert.That(query.SelectClause.Comment, Is.EqualTo("first second"));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo("`emp`.`dept`"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("`emp`.`name`"));
            Assert.That(query.OrderByClause.Comment, Is.EqualTo("by name"));
            Assert.That(query.HavingClause.Clause, Is.EqualTo("`emp`.`dept` = @dept"));
            Assert.That(query.WhereClause.Clause, Is.EqualTo("`emp`.`active` = TRUE or `emp`.`id` = @id"));
            Assert.That(query.WhereClause.Comment, Is.EqualTo("or this"));
        });
    }

    [Test]
    public void AddExpressions_Null_Throw()
    {
        var query = new MySqlQuery();

        Assert.Multiple(() =>
        {
            Assert.That(() => query.AddSelectExpression(null!), Throws.ArgumentNullException);
            Assert.That(() => query.AddWhereExpression(null!), Throws.ArgumentNullException);
            Assert.That(() => query.AddGroupByExpression(null!), Throws.ArgumentNullException);
            Assert.That(() => query.AddOrderByExpression(null!), Throws.ArgumentNullException);
            Assert.That(() => query.AddHavingExpression(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void GetSelectExpressions_ReadMySqlParameters() =>
        Assert.That(new MySqlQuery("?", "t").GetSelectExpressions().Single(), Is.InstanceOf<ParameterLiteralExpression>());

    [TestCase(null)]
    [TestCase("  ")]
    public void Parse_Blank_Throws(string? sql) =>
        Assert.That(() => MySqlQuery.Parse(sql!), Throws.ArgumentNullException);

    [Test]
    public void Parse_NotASelect_ThrowsFormatException() =>
        Assert.That(() => MySqlQuery.Parse("UPDATE t SET a = 1"),
            Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse SQL statement: SQL statement must start with WITH or SELECT."));

    [Test]
    public void TryParse_Blank_Fails()
    {
        var parsed = MySqlQuery.TryParse(" ", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
        });
    }

    [Test]
    public void TryParse_TwoArguments_Parses()
    {
        var parsed = MySqlQuery.TryParse("SELECT 1", out var query);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(query.SelectClause.Clause, Is.EqualTo("1"));
        });
    }

    [Test]
    public void Parse_LimitWithNothingAfterIt_StaysInOrderBy()
    {
        var query = MySqlQuery.Parse("SELECT a FROM t LIMIT");

        Assert.Multiple(() =>
        {
            Assert.That(query.FromClause.Clause, Is.EqualTo("t"));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo("LIMIT"));
            Assert.That(query.IsUsingFetchClause, Is.False);
        });
    }

    [TestCase('I')]
    [TestCase('U')]
    [TestCase('D')]
    [TestCase('C')]
    public void DmlAndCallParse_Blank_Throws(char kind)
    {
        TestDelegate parse = kind switch
        {
            'I' => () => Breakdowns.MySql.InsertBreakdown.Parse(" "),
            'U' => () => Breakdowns.MySql.UpdateBreakdown.Parse(" "),
            'D' => () => Breakdowns.MySql.DeleteBreakdown.Parse(" "),
            _ => () => Breakdowns.MySql.ProcedureBreakdown.Parse(" "),
        };

        Assert.That(parse, Throws.ArgumentNullException);
    }

    [Test]
    public void DmlAndCallParse_WrongStatement_ThrowsFormatException()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => Breakdowns.MySql.InsertBreakdown.Parse("SELECT 1"),
                Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse INSERT statement: SQL statement must start with INSERT."));
            Assert.That(() => Breakdowns.MySql.UpdateBreakdown.Parse("SELECT 1"),
                Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse UPDATE statement: SQL statement must start with UPDATE."));
            Assert.That(() => Breakdowns.MySql.DeleteBreakdown.Parse("SELECT 1"),
                Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse DELETE statement: SQL statement must start with DELETE."));
            Assert.That(() => Breakdowns.MySql.ProcedureBreakdown.Parse("SELECT 1"),
                Throws.InstanceOf<FormatException>().With.Message.EqualTo("Failed to parse procedure call: SQL statement must start with CALL."));
        });
    }

    [Test]
    public void DmlAndCallTryParse_TwoArgumentOverloads_Parse()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Breakdowns.MySql.InsertBreakdown.TryParse("INSERT INTO t (a) VALUES (?)", out _), Is.True);
            Assert.That(Breakdowns.MySql.UpdateBreakdown.TryParse("UPDATE t SET a = ?", out _), Is.True);
            Assert.That(Breakdowns.MySql.DeleteBreakdown.TryParse("DELETE FROM t WHERE a = ?", out _), Is.True);
            Assert.That(Breakdowns.MySql.ProcedureBreakdown.TryParse("CALL p", out _), Is.True);
        });
    }

    [TestCase("  SELECT 1  ", typeof(Breakdowns.MySql.QueryBreakdown))]
    [TestCase("WITH a AS (SELECT 1) SELECT * FROM a", typeof(Breakdowns.MySql.QueryBreakdown))]
    [TestCase("INSERT INTO t VALUES (1)", typeof(Breakdowns.MySql.InsertBreakdown))]
    [TestCase("UPDATE t SET a = 1", typeof(Breakdowns.MySql.UpdateBreakdown))]
    [TestCase("DELETE FROM t", typeof(Breakdowns.MySql.DeleteBreakdown))]
    [TestCase("BEGIN END", typeof(Breakdowns.MySql.BlockBreakdown))]
    [TestCase("lbl: BEGIN END lbl", typeof(Breakdowns.MySql.BlockBreakdown))]
    [TestCase("CALL p", typeof(Breakdowns.MySql.ProcedureBreakdown))]
    [TestCase("REPLACE INTO t VALUES (1)", typeof(RawSqlBreakdown))]
    [TestCase("UPDATE t", typeof(RawSqlBreakdown))]
    [TestCase("", typeof(RawSqlBreakdown))]
    public void StatementBreakdown_BreaksDownByTheFirstWord(string sql, Type expected)
    {
        var breakdown = StatementBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(breakdown, Is.InstanceOf(expected));
            Assert.That(breakdown.RawSql, Is.EqualTo(sql.Trim()));
        });
    }

    [Test]
    public void StatementBreakdown_Null_Throws() =>
        Assert.That(() => StatementBreakdown.Parse(null!), Throws.ArgumentNullException);

    [Test]
    public void Collection_FromBreakdowns_HoldsThem()
    {
        var collection = new MySqlCollection(new ISqlBreakdown[] { MySqlQuery.Parse("SELECT 1") });

        Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
    }

    [Test]
    public void Collection_FromNull_IsEmpty() =>
        Assert.That(new MySqlCollection(null!).QueryBreakdowns, Is.Empty);

    [Test]
    public void Collection_Analysis_CoversEveryQuery()
    {
        var collection = new MySqlCollection();
        collection.ParseScript(string.Join("\n",
            "SELECT id, name FROM employees WHERE dept = @dept;",
            "SELECT id FROM departments WHERE id = @dept AND x = ?;",
            "UPDATE employees SET name = 'x' WHERE id = 1;"));
        IQueryBreakdownCollectionView view = collection;
        var usage = collection.GetParameterUsageReport().ToDictionary(record => record.ParameterName);

        Assert.Multiple(() =>
        {
            Assert.That(collection.GetQuerySummaries().Count(), Is.EqualTo(2));
            Assert.That(collection.GetTotalSelectedColumns(), Is.EqualTo(3));
            Assert.That(collection.GetUniqueTableReferences(), Is.EquivalentTo(new[] { "employees", "departments" }));
            Assert.That(usage.Keys, Is.EquivalentTo(new[] { "@dept", "?" }));
            Assert.That(usage["@dept"].UsedInQueryCount, Is.EqualTo(2));
            Assert.That(usage["@dept"].IsUsedInAllQueries, Is.True);
            Assert.That(usage["?"].UsedInQueryCount, Is.EqualTo(1));
            Assert.That(usage["?"].IsUsedInAllQueries, Is.False);
            Assert.That(view.QueryCount, Is.EqualTo(2));
            Assert.That(view.UniqueParameterCount, Is.EqualTo(2));
            Assert.That(view.TotalSelectedColumns, Is.EqualTo(3));
            Assert.That(view.UniqueTableCount, Is.EqualTo(2));
            Assert.That(view.QueriesForReport, Has.Count.EqualTo(2));
            Assert.That(view.ParameterUsageRecords.Count(), Is.EqualTo(2));
        });
    }

    [Test]
    public void SplitStatements_UnclosedStringVersionCommentAndAssignment()
    {
        var statements = MySqlCollection.SplitStatements("/*!40101 SET NAMES utf8 */;\nSELECT 1 FROM DUAL;\nBEGIN SET x := 1; END;\nSELECT 'abc");

        Assert.That(statements, Is.EqualTo(new[] { "/*!40101 SET NAMES utf8 */", "SELECT 1 FROM DUAL", "BEGIN SET x := 1; END", "SELECT 'abc" }));
    }

    [Test]
    public void Parser_RemovesMySqlComments_ButNotVersionCommentsStringsOrNames()
    {
        var parser = new StatementParser();
        const string sql = "SELECT 1 # c\n-- d\n/* e */ /*!50000 x */ '#' `--` a--1 /* open";

        var text = parser.ExtractSqlComments(sql, out var comments);

        Assert.Multiple(() =>
        {
            Assert.That(text, Is.EqualTo("SELECT 1 \n\n /*!50000 x */ '#' `--` a--1 "));
            Assert.That(comments, Is.EqualTo(new[] { "# c", "-- d", "/* e */", "/* open" }));
            Assert.That(parser.RemoveSqlComments(sql), Is.EqualTo(text));
        });
    }

    [TestCase("SELECT 1 # end", "SELECT 1 ")]
    [TestCase("SELECT 1 --", "SELECT 1 ")]
    public void Parser_LineCommentAtTheEnd_IsRemoved(string sql, string expected) =>
        Assert.That(new StatementParser().RemoveSqlComments(sql), Is.EqualTo(expected));

    [Test]
    public void Parser_ExtractParameters()
    {
        var parser = new StatementParser();
        var parameters = new Dictionary<string, object>();

        parser.ExtractParameters(parameters, "SELECT ?, @a, @a, @@b, '@c', `?` FROM t WHERE x = ?");
        parser.ExtractParameters(parameters, "");
        parser.ExtractParameters(null!, "SELECT @d");

        Assert.That(parameters.Keys, Is.EquivalentTo(new[] { "?", "@a" }));
    }

    [Test]
    public void Parser_TryParseSelectStatement_Null_Throws() =>
        Assert.That(() => new StatementParser().TryParseSelectStatement(null!, out _, out _), Throws.ArgumentNullException);

    [Test]
    public void ExpressionParser_ColumnTokens()
    {
        var parser = new ParserProbe();

        Assert.Multiple(() =>
        {
            Assert.That(parser.Id("12_revenue"), Is.EqualTo(12));
            Assert.That(parser.Id("revenue"), Is.GreaterThanOrEqualTo(0));
            Assert.That(parser.Name("Revenue"), Is.EqualTo("Revenue"));
            Assert.That(() => parser.Id(null!), Throws.ArgumentNullException);
            Assert.That(() => parser.Name(null!), Throws.ArgumentNullException);
            Assert.That(() => parser.Factor(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void ExpressionFactory_CanBeDerived()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new FactoryProbe(), Is.InstanceOf<MySqlExpressionFactory>());
            Assert.That(new FactoryProbe(TimeProvider.System), Is.InstanceOf<MySqlExpressionFactory>());
        });
    }

    private sealed class ParserProbe : StatementExpressionParser
    {
        public int Id(string token) => GetColumnIdFromToken(token);

        public string Name(string token) => GetDefaultColumnName(token);

        public Expression Factor(IStatementReader reader) => GrabFactor(reader);
    }

    private sealed class FactoryProbe : MySqlExpressionFactory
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
