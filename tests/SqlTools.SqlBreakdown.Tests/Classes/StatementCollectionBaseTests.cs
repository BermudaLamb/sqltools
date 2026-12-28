using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;
using MockStatement = SqlTools.SqlBreakdown.Tests.SqlBreakdownCollectionTests.SqlBreakdownCollectionTestBase.MockSqlBreakdown;

namespace SqlTools.SqlBreakdown.Tests.Classes;

/// <summary>
/// <see cref="StatementCollectionBase{TQuery}"/> (#327): the queries among a script's statements, the analysis and
/// view members over them, and reading and writing a script.
/// </summary>
[TestFixture]
public class StatementCollectionBaseTests
{
    /// <summary>
    /// A dialect that splits at semicolons, reads each SELECT as a query and keeps anything else as its text.
    /// </summary>
    private sealed class TestCollection : StatementCollectionBase<QueryBreakdown>
    {
        public TestCollection() : base()
        {
        }

        public TestCollection(IEnumerable<ISqlBreakdown> breakdowns) : base(breakdowns)
        {
        }

        protected override string DefaultSeparator => ";";

        public override string GetScript()
            => string.Join(Environment.NewLine, Breakdowns.Select(breakdown => breakdown.GetSql().Trim() + ";"));

        protected override IEnumerable<ISqlBreakdown> ReadScript(string script)
        {
            foreach (var statement in script.Split(';').Select(part => part.Trim()).Where(part => part.Length > 0))
            {
                if (statement == "FAIL") throw new FormatException("Unreadable statement.");

                yield return statement.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
                    ? QueryBreakdown.Parse(statement)
                    : new MockStatement(statement);
            }
        }
    }

    private static TestCollection Script()
    {
        var collection = new TestCollection();
        collection.ParseScript("SELECT Id, Name FROM Users WHERE Id = @id; UPDATE Users SET Name = 'x'; SELECT Total FROM Orders");
        return collection;
    }

    [Test]
    public void QueryBreakdowns_AreTheQueriesAmongTheStatements()
    {
        var collection = Script();

        Assert.Multiple(() =>
        {
            Assert.That(collection, Has.Count.EqualTo(3));
            Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(2));
            Assert.That(collection.QueryBreakdowns[0], Is.SameAs(collection.Breakdowns[0]));
            Assert.That(collection.QueryBreakdowns[1], Is.SameAs(collection.Breakdowns[2]));
        });
    }

    [Test]
    public void QueryBreakdowns_FollowABreakdownAddedInCode()
    {
        var collection = Script();
        var added = new QueryBreakdown("Id", "Products");

        collection.Add(added);

        Assert.That(collection.QueryBreakdowns[^1], Is.SameAs(added));
    }

    [Test]
    public void Constructor_WithBreakdowns_KeepsThemInOrder()
    {
        var query = new QueryBreakdown("Id", "Users");
        var other = new MockStatement("DELETE FROM Users");

        var collection = new TestCollection([other, query]);

        Assert.Multiple(() =>
        {
            Assert.That(collection.Breakdowns, Is.EqualTo(new ISqlBreakdown[] { other, query }));
            Assert.That(collection.QueryBreakdowns, Is.EqualTo(new[] { query }));
        });
    }

    [Test]
    public void Constructor_WithNull_IsEmpty()
    {
        var collection = new TestCollection(null!);

        Assert.Multiple(() =>
        {
            Assert.That(collection.IsEmpty, Is.True);
            Assert.That(collection.QueryBreakdowns, Is.Empty);
        });
    }

    [Test]
    public void ParseScript_ReplacesTheBreakdowns()
    {
        var collection = Script();

        collection.ParseScript("SELECT 1 AS One FROM Dual");

        Assert.Multiple(() =>
        {
            Assert.That(collection, Has.Count.EqualTo(1));
            Assert.That(collection.QueryBreakdowns, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void ParseScript_ThatCantBeRead_LeavesTheBreakdowns()
    {
        var collection = Script();
        var before = collection.Breakdowns.ToList();

        Assert.Throws<FormatException>(() => collection.ParseScript("SELECT Id FROM Users; FAIL"));
        Assert.That(collection.Breakdowns, Is.EqualTo(before));
    }

    [Test]
    public void GetScript_IsTheDialects()
    {
        var collection = new TestCollection([new MockStatement("DELETE FROM Users"), new MockStatement("DROP TABLE Users")]);

        Assert.That(collection.GetScript(), Is.EqualTo($"DELETE FROM Users;{Environment.NewLine}DROP TABLE Users;"));
    }

    [Test]
    public void Analysis_CoversTheQueries()
    {
        var collection = Script();

        Assert.Multiple(() =>
        {
            Assert.That(collection.GetTotalSelectedColumns(), Is.EqualTo(3));
            Assert.That(collection.GetUniqueTableReferences(), Is.EquivalentTo(new[] { "Users", "Orders" }));
            Assert.That(collection.GetQuerySummaries().Select(summary => summary.Index), Is.EqualTo(new[] { 0, 1 }));
        });
    }

    [Test]
    public void GetParameterUsageReport_CountsTheQueriesUsingEachParameter()
    {
        var collection = Script();

        var usage = collection.GetParameterUsageReport().Single();

        Assert.Multiple(() =>
        {
            Assert.That(usage.ParameterName, Does.Contain("id"));
            Assert.That(usage.UsedInQueryCount, Is.EqualTo(1));
            Assert.That(usage.TotalQueries, Is.EqualTo(2));
            Assert.That(usage.IsUsedInAllQueries, Is.False);
        });
    }

    [Test]
    public void GetParameterUsageReport_ParameterInEveryQuery_IsUsedInAll()
    {
        var collection = new TestCollection();
        collection.ParseScript("SELECT Id FROM Users WHERE Id = @id; SELECT Total FROM Orders WHERE UserId = @id");

        var usage = collection.GetParameterUsageReport().Single();

        Assert.Multiple(() =>
        {
            Assert.That(usage.UsedInQueryCount, Is.EqualTo(2));
            Assert.That(usage.IsUsedInAllQueries, Is.True);
        });
    }

    [Test]
    public void View_ReportsTheQueries()
    {
        var collection = Script();
        IQueryBreakdownCollectionView view = collection;

        Assert.Multiple(() =>
        {
            Assert.That(view.QueryCount, Is.EqualTo(2));
            Assert.That(view.TotalSelectedColumns, Is.EqualTo(collection.GetTotalSelectedColumns()));
            Assert.That(view.UniqueTableCount, Is.EqualTo(2));
            Assert.That(view.UniqueParameterCount, Is.EqualTo(collection.GetAllUniqueParameters().Count()));
            Assert.That(view.QueriesForReport, Is.EqualTo(collection.QueryBreakdowns));
            Assert.That(view.ParameterUsageRecords, Is.EqualTo(collection.GetParameterUsageReport()));
        });
    }

    [Test]
    public void View_EmptyCollection_ReportsNothing()
    {
        IQueryBreakdownCollectionView view = new TestCollection();

        Assert.Multiple(() =>
        {
            Assert.That(view.QueryCount, Is.Zero);
            Assert.That(view.TotalSelectedColumns, Is.Zero);
            Assert.That(view.UniqueTableCount, Is.Zero);
            Assert.That(view.UniqueParameterCount, Is.Zero);
            Assert.That(view.QueriesForReport, Is.Empty);
            Assert.That(view.ParameterUsageRecords, Is.Empty);
        });
    }
}
