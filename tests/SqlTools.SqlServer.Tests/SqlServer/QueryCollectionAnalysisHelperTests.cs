using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class QueryCollectionAnalysisHelperTests
{
    private static QueryBreakdown Query(string select, string from, params (string Name, object? Value)[] parameters)
    {
        var query = new QueryBreakdown(select, from);
        foreach (var (name, value) in parameters)
        {
            query.Parameters[name] = value!;
        }
        return query;
    }

    // ---- GetTotalSelectedColumns ----

    [Test]
    public void GetTotalSelectedColumns_Empty_IsZero() =>
        Assert.That(QueryCollectionAnalysisHelper.GetTotalSelectedColumns([]), Is.Zero);

    [Test]
    public void GetTotalSelectedColumns_AddsUpEveryQuery_AndCountsNoSelectAsZero()
    {
        var queries = new[] { Query("id, name", "Users"), Query("total", "Orders"), new QueryBreakdown() };

        Assert.That(QueryCollectionAnalysisHelper.GetTotalSelectedColumns(queries), Is.EqualTo(3));
    }

    // ---- GetUniqueTableReferences ----

    [Test]
    public void GetUniqueTableReferences_Empty_IsEmpty() =>
        Assert.That(QueryCollectionAnalysisHelper.GetUniqueTableReferences([]), Is.Empty);

    [Test]
    public void GetUniqueTableReferences_DropsAliases_AndDuplicatesAcrossQueries_IgnoringCase()
    {
        var queries = new[]
        {
            Query("id", "Users u"),
            Query("id", "users AS x, Orders o"),
            Query("id", "dbo.Orders"),
            new QueryBreakdown(),
        };

        Assert.That(
            QueryCollectionAnalysisHelper.GetUniqueTableReferences(queries),
            Is.EquivalentTo(new[] { "Users", "Orders", "dbo.Orders" }));
    }

    // The extraction is best-effort (as its docs say): it splits on commas only,
    // so a table brought in by JOIN isn't listed. Pinned as it is today.
    [Test]
    public void GetUniqueTableReferences_ListsOnlyTheFirstTableOfAJoin()
    {
        var queries = new[] { Query("u.id", "Users u JOIN Orders o ON o.user_id = u.id") };

        Assert.That(QueryCollectionAnalysisHelper.GetUniqueTableReferences(queries), Is.EqualTo(new[] { "Users" }));
    }

    [Test]
    public void GetUniqueTableReferences_SkipsEmptyPartsOfTheFromClause()
    {
        var queries = new[] { Query("id", "Users, , Orders") };

        Assert.That(QueryCollectionAnalysisHelper.GetUniqueTableReferences(queries), Is.EquivalentTo(new[] { "Users", "Orders" }));
    }

    // ---- GetQuerySummaries ----

    [Test]
    public void GetQuerySummaries_OnePerQuery_WithTheRightFields()
    {
        var full = new QueryBreakdown("id, name", "Users", "id = 1", "name");
        full.GroupByClause.Clause = "name";
        full.HavingClause.Clause = "COUNT(*) > 1";
        full.AddWithClause("recent", new QueryBreakdown("id", "Orders"));
        full.AddParameter("@id", 1);

        var summaries = QueryCollectionAnalysisHelper.GetQuerySummaries([full, new QueryBreakdown()]).ToList();

        Assert.That(summaries, Has.Count.EqualTo(2));
        var (first, second) = (summaries[0], summaries[1]);
        Assert.Multiple(() =>
        {
            Assert.That(first.Index, Is.Zero);
            Assert.That(first.HasSelectClause, Is.True);
            Assert.That(first.HasFromClause, Is.True);
            Assert.That(first.HasWhereClause, Is.True);
            Assert.That(first.HasGroupByClause, Is.True);
            Assert.That(first.HasHavingClause, Is.True);
            Assert.That(first.HasOrderByClause, Is.True);
            Assert.That(first.HasCTE, Is.True);
            Assert.That(first.ColumnCount, Is.EqualTo(2));
            Assert.That(first.ParameterCount, Is.EqualTo(1));
            // Joins aren't detected yet; both are always reported as none.
            Assert.That(first.HasJoins, Is.False);
            Assert.That(first.JoinCount, Is.Zero);

            Assert.That(second.Index, Is.EqualTo(1));
            Assert.That(second.HasSelectClause, Is.False);
            Assert.That(second.HasFromClause, Is.False);
            Assert.That(second.HasWhereClause, Is.False);
            Assert.That(second.HasGroupByClause, Is.False);
            Assert.That(second.HasHavingClause, Is.False);
            Assert.That(second.HasOrderByClause, Is.False);
            Assert.That(second.HasCTE, Is.False);
            Assert.That(second.ColumnCount, Is.Zero);
            Assert.That(second.ParameterCount, Is.Zero);
        });
    }

    // ---- SynchronizeParameters ----

    [Test]
    public void SynchronizeParameters_TheLastValueWins_OnlyWhereTheParameterIsDefined()
    {
        var first = Query("id", "a", ("@id", 1), ("@region", "East"));
        var second = Query("id", "b", ("@id", 2));
        var third = Query("id", "c");

        QueryCollectionAnalysisHelper.SynchronizeParameters([first, second, third]);

        Assert.Multiple(() =>
        {
            Assert.That(first.Parameters["@id"], Is.EqualTo(2));
            Assert.That(second.Parameters["@id"], Is.EqualTo(2));
            Assert.That(first.Parameters["@region"], Is.EqualTo("East"));
            Assert.That(second.Parameters.ContainsKey("@region"), Is.False);
            Assert.That(third.Parameters, Is.Empty);
        });
    }

    [Test]
    public void SynchronizeParameters_ALaterNullValue_OverwritesEarlierOnes()
    {
        var first = Query("id", "a", ("@id", 1));
        var second = Query("id", "b", ("@id", null));

        QueryCollectionAnalysisHelper.SynchronizeParameters(new List<QueryBreakdown> { first, second });

        Assert.That(first.Parameters["@id"], Is.Null);
    }

    [Test]
    public void SynchronizeParameters_NoQueries_DoesNothing() =>
        Assert.DoesNotThrow(() => QueryCollectionAnalysisHelper.SynchronizeParameters([]));

    // ---- GetCombinedParameters ----

    [Test]
    public void GetCombinedParameters_LaterQueriesWin_IgnoringCase_AndKeepNulls()
    {
        var parsed = new QueryBreakdown("id", "a");
        parsed.AddParameter("@id", 1);
        var later = Query("id", "b", ("@ID", 5), ("@none", null));

        var combined = QueryCollectionAnalysisHelper.GetCombinedParameters([parsed, later]);

        Assert.Multiple(() =>
        {
            Assert.That(combined, Has.Count.EqualTo(2));
            Assert.That(combined["@id"], Is.EqualTo(5));
            Assert.That(combined.ContainsKey("@none"), Is.True);
            Assert.That(combined["@none"], Is.Null);
        });
    }

    [Test]
    public void GetCombinedParameters_TheDictionaryOverridesTheParsedList_WithinAQuery()
    {
        var query = new QueryBreakdown("id", "a");
        query.AddParameter("@id", 1);
        query.Parameters["@id"] = 9;

        Assert.That(QueryCollectionAnalysisHelper.GetCombinedParameters([query])["@id"], Is.EqualTo(9));
    }

    [Test]
    public void GetCombinedParameters_NoQueries_IsEmpty() =>
        Assert.That(QueryCollectionAnalysisHelper.GetCombinedParameters([]), Is.Empty);

    // ---- GetParameterUsage ----

    [Test]
    public void GetParameterUsage_CountsTheQueriesUsingEachParameter_AgainstTheTotal()
    {
        var parsed = new QueryBreakdown("id", "a");
        parsed.AddParameter("@id", 1);
        var manual = Query("id", "b", ("@id", 2), ("@region", "East"));
        var none = Query("id", "c");

        var usage = QueryCollectionAnalysisHelper.GetParameterUsage([parsed, manual, none])
            .ToDictionary(u => u.Name);

        Assert.Multiple(() =>
        {
            Assert.That(usage.Keys, Is.EquivalentTo(new[] { "@id", "@region" }));
            Assert.That(usage["@id"].UsedInQueryCount, Is.EqualTo(2));
            Assert.That(usage["@id"].TotalQueries, Is.EqualTo(3));
            Assert.That(usage["@id"].Value, Is.EqualTo(2));
            Assert.That(usage["@region"].UsedInQueryCount, Is.EqualTo(1));
            Assert.That(usage["@region"].Value, Is.EqualTo("East"));
        });
    }

    [Test]
    public void GetParameterUsage_UsedByEveryQuery_MatchesTheTotal()
    {
        var usage = QueryCollectionAnalysisHelper.GetParameterUsage([Query("id", "a", ("@id", 1)), Query("id", "b", ("@id", 1))]).Single();

        Assert.That(usage.UsedInQueryCount, Is.EqualTo(usage.TotalQueries));
    }

    [Test]
    public void GetParameterUsage_NoQueries_IsEmpty() =>
        Assert.That(QueryCollectionAnalysisHelper.GetParameterUsage([]), Is.Empty);
}
