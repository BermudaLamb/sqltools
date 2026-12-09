using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class QueryBreakdownCollectionBaseTests
{
    /// <summary>The smallest concrete collection, so the base is tested on its own.</summary>
    private sealed class TestCollection : QueryBreakdownCollectionBase<QueryBreakdown>
    {
        public TestCollection() { }

        public TestCollection(IEnumerable<QueryBreakdown> queries) : base(queries) { }

        public Dictionary<string, object?> Combined() => GetCombinedParameterDictionary();
    }

    private static QueryBreakdown Query(string select, string from, string where = "", string orderBy = "") =>
        new(select, from, where, orderBy);

    // ---- Constructors ----

    [Test]
    public void DefaultConstructor_IsEmpty()
    {
        var collection = new TestCollection();

        Assert.Multiple(() =>
        {
            Assert.That(collection.QueryBreakdowns, Is.Empty);
            Assert.That(collection, Has.Count.EqualTo(0));
        });
    }

    [Test]
    public void Constructor_WithQueries_KeepsThemInOrder_InBothLists()
    {
        var a = Query("id", "a");
        var b = Query("id", "b");

        var collection = new TestCollection([a, b]);

        Assert.Multiple(() =>
        {
            Assert.That(collection.QueryBreakdowns, Is.EqualTo(new[] { a, b }));
            Assert.That(collection.Breakdowns, Is.EqualTo(new[] { a, b }));
        });
    }

    [Test]
    public void Constructor_WithNull_IsEmpty()
    {
        var collection = new TestCollection(null!);

        Assert.Multiple(() =>
        {
            Assert.That(collection.QueryBreakdowns, Is.Empty);
            Assert.That(collection, Has.Count.EqualTo(0));
        });
    }

    // ---- Add / AddRange / Remove / Clear ----

    [Test]
    public void Add_And_AddRange_AppendToBothLists()
    {
        var collection = new TestCollection();
        var a = Query("id", "a");
        var b = Query("id", "b");
        var c = Query("id", "c");

        collection.Add(a);
        collection.AddRange([b, c]);

        Assert.Multiple(() =>
        {
            Assert.That(collection.QueryBreakdowns, Is.EqualTo(new[] { a, b, c }));
            Assert.That(collection, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public void Add_And_AddRange_RejectNull()
    {
        var collection = new TestCollection();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => collection.Add(null!));
            Assert.Throws<ArgumentNullException>(() => collection.AddRange(null!));
        });
    }

    [Test]
    public void Remove_TakesTheQueryOutOfBothLists()
    {
        var a = Query("id", "a");
        var b = Query("id", "b");
        var collection = new TestCollection([a, b]);

        var removed = collection.Remove(a);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.True);
            Assert.That(collection.QueryBreakdowns, Is.EqualTo(new[] { b }));
            Assert.That(collection, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Remove_AQueryNotInTheCollection_IsFalse_AndChangesNothing()
    {
        var collection = new TestCollection([Query("id", "a")]);

        var removed = collection.Remove(Query("id", "other"));

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.False);
            Assert.That(collection, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Clear_EmptiesBothLists()
    {
        var collection = new TestCollection([Query("id", "a"), Query("id", "b")]);

        collection.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(collection.QueryBreakdowns, Is.Empty);
            Assert.That(collection, Has.Count.EqualTo(0));
        });
    }

    // ---- Where* filters ----

    private static (TestCollection Collection, QueryBreakdown Users, QueryBreakdown Orders) Sample()
    {
        var users = Query("id, Name", "Users", "id = 1", "Name");
        users.GroupByClause.Clause = "Name";
        var orders = Query("total", "Orders");
        return (new TestCollection([users, orders]), users, orders);
    }

    [Test]
    public void WhereSelectContains_MatchesIgnoringCase()
    {
        var (collection, users, _) = Sample();

        Assert.Multiple(() =>
        {
            Assert.That(collection.WhereSelectContains("NAME"), Is.EqualTo(new[] { users }));
            Assert.That(collection.WhereSelectContains("missing"), Is.Empty);
        });
    }

    [Test]
    public void WhereTableContains_MatchesIgnoringCase()
    {
        var (collection, _, orders) = Sample();

        Assert.Multiple(() =>
        {
            Assert.That(collection.WhereTableContains("order"), Is.EqualTo(new[] { orders }));
            Assert.That(collection.WhereTableContains("missing"), Is.Empty);
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void WhereSelectContains_And_WhereTableContains_RejectBlankText(string? text)
    {
        var (collection, _, _) = Sample();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => collection.WhereSelectContains(text!));
            Assert.Throws<ArgumentNullException>(() => collection.WhereTableContains(text!));
        });
    }

    [Test]
    public void ClauseFilters_SplitTheQueriesByWhichClausesTheyHave()
    {
        var (collection, users, orders) = Sample();

        Assert.Multiple(() =>
        {
            Assert.That(collection.WhereHaveWhereClause(), Is.EqualTo(new[] { users }));
            Assert.That(collection.WhereHaveNoWhereClause(), Is.EqualTo(new[] { orders }));
            Assert.That(collection.WhereHaveGroupByClause(), Is.EqualTo(new[] { users }));
            Assert.That(collection.WhereHaveOrderByClause(), Is.EqualTo(new[] { users }));
        });
    }

    [Test]
    public void ClauseFilters_OnAnEmptyCollection_AreEmpty()
    {
        var collection = new TestCollection();

        Assert.Multiple(() =>
        {
            Assert.That(collection.WhereHaveWhereClause(), Is.Empty);
            Assert.That(collection.WhereHaveNoWhereClause(), Is.Empty);
            Assert.That(collection.WhereHaveGroupByClause(), Is.Empty);
            Assert.That(collection.WhereHaveOrderByClause(), Is.Empty);
        });
    }

    // ---- Analysis passthroughs ----

    [Test]
    public void Analysis_GoesThroughTheHelper()
    {
        var (collection, users, orders) = Sample();
        users.Parameters["@id"] = 1;
        orders.Parameters["@id"] = 2;

        collection.SynchronizeParameters();

        Assert.Multiple(() =>
        {
            Assert.That(collection.GetTotalSelectedColumns(), Is.EqualTo(3));
            Assert.That(collection.GetUniqueTableReferences(), Is.EquivalentTo(new[] { "Users", "Orders" }));
            Assert.That(users.Parameters["@id"], Is.EqualTo(2));
            Assert.That(collection.Combined()["@id"], Is.EqualTo(2));
        });
    }
}
