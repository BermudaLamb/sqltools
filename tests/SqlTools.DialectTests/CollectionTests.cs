using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Interfaces;
using SqlTools.SqlBreakdown.Interfaces.QueryEngine;

namespace SqlTools.DialectTests;

/// <summary>
/// A collection of statements (#239): it keeps one list, so its queries are always its breakdowns that are queries;
/// it writes the dialect's separator; and a separator in a string or a comment separates nothing.
/// </summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class CollectionTests<TDialect> : DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    [Test]
    public void Separator_ByDefault_IsTheDialects()
    {
        Assert.That(Dialect.CreateCollection().Separator, Is.EqualTo(Dialect.StatementSeparator));
    }

    [Test]
    public void GetCombinedSql_TwoQueries_HasTheDialectsSeparatorBetweenThem()
    {
        var first = SelectIdFromT();
        var second = SelectIdFromT();
        second.FromClause = "u";
        var collection = Dialect.CreateCollection();
        collection.AddRange([first, second]);

        var firstSql = first.GetSql(false);
        var secondSql = second.GetSql(false);
        var nl = Environment.NewLine;
        var expected = Dialect.StatementSeparator == ";"
            ? $"{Terminated(firstSql)}{nl}{nl}{secondSql}"
            : $"{firstSql}{nl}{Dialect.StatementSeparator}{nl}{nl}{secondSql}";

        Assert.That(collection.GetCombinedSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void Parse_SeparatorInAString_SeparatesNothing()
    {
        var collection = Dialect.ParseScript(Script($"SELECT 'a{SeparatorInText}b' AS x FROM t", "SELECT id FROM u"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(collection, Has.Count.EqualTo(2));
            Assert.That(collection.GetAt(0).GetSql(), Does.Contain("'a"));
            Assert.That(collection.GetAt(1).GetSql(), Does.Contain("u"));
        }
    }

    [Test]
    public void Parse_SeparatorInABlockComment_SeparatesNothing()
    {
        var collection = Dialect.ParseScript(Script($"SELECT id /* a{SeparatorInText}b */ FROM t", "SELECT id FROM u"));

        Assert.That(collection, Has.Count.EqualTo(2));
    }

    [Test]
    public void Parse_SemicolonInALineComment_SeparatesNothing()
    {
        var collection = Dialect.ParseScript(Script("SELECT id -- a;b\nFROM t", "SELECT id FROM u"));

        Assert.That(collection, Has.Count.EqualTo(2));
    }

    [Test]
    public void Add_ThroughTheBaseType_IsAmongTheQueries()
    {
        SqlBreakdownCollection collection = Dialect.CreateCollection();
        var query = SelectIdFromT();

        collection.Add(query);

        AssertQueriesAre(collection, query);
    }

    [Test]
    public void Add_AsAnICollection_IsAmongTheQueries()
    {
        var collection = Dialect.CreateCollection();
        var query = SelectIdFromT();

        ((ICollection<ISqlBreakdown>)collection).Add(query);

        AssertQueriesAre(collection, query);
    }

    [Test]
    public void AddRange_ThroughTheBaseType_AreAmongTheQueries()
    {
        SqlBreakdownCollection collection = Dialect.CreateCollection();
        var first = SelectIdFromT();
        var second = SelectIdFromT();

        collection.AddRange([first, second]);

        AssertQueriesAre(collection, first, second);
    }

    [Test]
    public void Remove_ThroughTheBaseType_IsNoLongerAQuery()
    {
        SqlBreakdownCollection collection = Dialect.CreateCollection();
        var first = SelectIdFromT();
        var second = SelectIdFromT();
        collection.AddRange([first, second]);

        collection.Remove(first);

        AssertQueriesAre(collection, second);
    }

    [Test]
    public void Clear_ThroughTheBaseType_LeavesNoQueries()
    {
        SqlBreakdownCollection collection = Dialect.CreateCollection();
        collection.Add(SelectIdFromT());

        collection.Clear();

        AssertQueriesAre(collection);
    }

    [Test]
    public void Parse_Queries_AreTheBreakdownsThatAreQueries()
    {
        var collection = Dialect.ParseScript(Script("SELECT id FROM t", "SELECT id FROM u"));

        Assert.That(View(collection).QueriesForReport, Is.EqualTo(collection.OfType<QueryBreakdown>()));
    }

    /// <summary>What a separator in a string or comment is: a semicolon, or GO on a line of its own.</summary>
    private static string SeparatorInText
        => Dialect.StatementSeparator == ";" ? ";" : $"\n{Dialect.StatementSeparator}\n";

    /// <summary>Two statements with the dialect's separator between them.</summary>
    private static string Script(string first, string second)
        => Dialect.StatementSeparator == ";" ? $"{first}; {second}" : $"{first}\n{Dialect.StatementSeparator}\n{second}";

    private static string Terminated(string sql)
    {
        var trimmed = sql.TrimEnd();
        return trimmed.EndsWith(';') ? trimmed : $"{trimmed};";
    }

    private static IQueryBreakdownCollectionView View(SqlBreakdownCollection collection)
        => (IQueryBreakdownCollectionView)collection;

    private static void AssertQueriesAre(SqlBreakdownCollection collection, params QueryBreakdown[] queries)
    {
        var view = View(collection);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(collection, Has.Count.EqualTo(queries.Length));
            Assert.That(view.QueryCount, Is.EqualTo(queries.Length));
            Assert.That(view.QueriesForReport, Has.Count.EqualTo(queries.Length));
            for (int i = 0; i < queries.Length && i < view.QueriesForReport.Count; i++)
            {
                Assert.That(view.QueriesForReport[i], Is.SameAs(queries[i]));
            }
        }
    }
}
