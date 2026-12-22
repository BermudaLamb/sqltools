using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;

namespace SqlTools.DialectTests;

/// <summary>What every dialect's query does when it's used through the base type (#244): the same as on its own type.</summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class ContractTests<TDialect> : DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    private static GenericColumnExpression Id => new("id", "t");

    [Test]
    public void AddExpressions_ThroughTheBaseType_AreWrittenInTheDialect()
    {
        var query = Dialect.Create();
        query.AddSelectExpression(Id);
        query.AddSelectExpression(Id);
        query.AddWhereExpression(Id == new ParameterExpression("since"));
        query.AddGroupByExpression(Id);
        query.AddHavingExpression(Id == new ParameterExpression("since"));
        query.AddOrderByExpression(Id);
        query.AddOrderByExpression(Id, SortDirection.Descending);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo($"{Dialect.Column}, {Dialect.Column}"));
            Assert.That(query.WhereClause.Clause, Does.Contain(Dialect.Column).And.Contain(Dialect.Parameter));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo(Dialect.Column));
            Assert.That(query.HavingClause.Clause, Does.Contain(Dialect.Column).And.Contain(Dialect.Parameter));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo($"{Dialect.Column}, {Dialect.Column} DESC"));
        }
    }

    [Test]
    public void SetParameterValue_AfterAddParameter_ReplacesItsValue()
    {
        var query = Dialect.Create();
        query.AddParameter("since", 1);
        query.SetParameterValue("since", 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.Parameters, Does.ContainKey(Dialect.Key));
            Assert.That(query.Parameters.Values, Is.All.EqualTo(2));
            Assert.That(query.Parameters.Keys, Has.None.StartsWith("@:").And.None.StartsWith("@$"));
            Assert.That(query.ParameterList.ToList(), Has.Count.EqualTo(1));
            Assert.That(query.GetParameterValue("since"), Is.EqualTo(2));
        }
    }

    [Test]
    public void MergeWith_AQueryOfTheDialect_KeepsItsParameterNames()
    {
        var other = Dialect.Create();
        other.FromClause.Clause = "u";
        other.AddParameter("since", 1);
        var query = Dialect.Create();
        query.MergeWith(other);

        Assert.That(query.Parameters, Is.EquivalentTo(other.Parameters));
    }

    [Test]
    public void MergeWith_AParameterWithNoValueThere_KeepsItsValueHere()
    {
        var query = Dialect.Create();
        query.AddParameter("since", 1);
        var other = Dialect.Create();
        other.AddParameter("since", null!);

        query.MergeWith(other);

        Assert.That(query.GetParameterValue("since"), Is.EqualTo(1));
    }

    [Test]
    public void AddWhereClause_Text_FindsTheDialectsParameter()
    {
        var query = Dialect.Create();
        query.AddWhereClause($"a = {Dialect.Parameter} /* why */");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo($"a = {Dialect.Parameter}"));
            Assert.That(query.WhereClause.Comment, Does.Contain("why"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { Dialect.Parameter }));
        }
    }

    [Test]
    public void AddWithClause_Text_IsReadInTheDialect()
    {
        var query = Dialect.Create();
        query.SelectClause.Clause = "id";
        query.FromClause.Clause = "c";
        query.AddWithClause("c", $"SELECT id FROM t ORDER BY id {Dialect.FiveRows}");

        Assert.That(OneLine(query.GetSql()), Does.Contain($"ORDER BY id {Dialect.FiveRows}"));
    }

    [Test]
    public void Clauses_SetFromText_AreWrittenLikeTheirClauseText()
    {
        var query = Dialect.Create();
        query.SelectClause = "a, b";
        query.FromClause = "t";
        query.WhereClause = "a = 1";
        query.GroupByClause = "a, b";
        query.HavingClause = "COUNT(*) > 1";
        query.OrderByClause = "a, b DESC";
        query.OffsetClause = "10";
        query.FetchClause = "5";

        var other = Dialect.Create();
        other.SelectClause.Clause = "a, b";
        other.FromClause.Clause = "t";
        other.WhereClause.Clause = "a = 1";
        other.GroupByClause.Clause = "a, b";
        other.HavingClause.Clause = "COUNT(*) > 1";
        other.OrderByClause.Clause = "a, b DESC";
        other.OffsetClause.Clause = "10";
        other.FetchClause.Clause = "5";

        Assert.That(query.GetSql(), Is.EqualTo(other.GetSql()).And.Contains("COUNT(*) > 1"));
    }

    [Test]
    public void GetMergedParameters_ParameterOfACteAddedInCode_HasTheDialectsKey()
    {
        var cte = SelectIdFromT();
        cte.AddParameter("since", 1);
        var query = SelectIdFromT();
        query.AddWithClause("c", cte);

        var merged = query.GetMergedParameters();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(merged, Does.ContainKey(Dialect.Key));
            Assert.That(merged[Dialect.Key], Is.EqualTo(1));
            Assert.That(merged.Keys, Has.None.StartsWith("@:").And.None.StartsWith("@$").And.None.StartsWith("@?"));
        }
    }

    // #239: the calls in one query held as the SQL Server type, then cloned and written. Every part of the SQL is in
    // the dialect, and so is every parameter key.
    [Test]
    public void BaseTypeCalls_InOneQuery_AreAllWrittenInTheDialect()
    {
        QueryBreakdown query = Dialect.Create();
        query.AddWithClause("c", $"SELECT id FROM t ORDER BY id {Dialect.FiveRows}");
        query.AddSelectExpression(Id);
        query.FromClause.Clause = "t";
        query.AddWhereExpression(Id == new ParameterExpression("since"));
        query.AddGroupByExpression(Id);
        query.AddHavingExpression(Id == new ParameterExpression("since"));
        query.AddOrderByExpression(Id, SortDirection.Descending);
        query.AddParameter("since", 1);
        query.SetParameterValue("since", 2);
        var other = Dialect.Create();
        other.AddParameter("until", 3);
        query.MergeWith(other);

        var clone = (QueryBreakdown)query.Clone();
        var sql = OneLine(clone.GetSql());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone, Is.TypeOf(query.GetType()));
            Assert.That(clone.GetSql(), Is.EqualTo(query.GetSql()));
            Assert.That(sql, Does.Contain($"ORDER BY id {Dialect.FiveRows}"));
            Assert.That(sql, Does.Contain($"SELECT {Dialect.Column}").And.Contain($"{Dialect.Column} DESC"));
            Assert.That(sql, Does.Contain(Dialect.Parameter));
            if (Dialect.Column != "[t].[id]") Assert.That(sql, Does.Not.Contain("[t]"));
            if (!Dialect.FiveRows.Contains("OFFSET 0 ROWS")) Assert.That(sql, Does.Not.Contain("OFFSET 0 ROWS"));
            if (!Dialect.Parameter.StartsWith('@')) Assert.That(sql, Does.Not.Contain("@since"));

            Assert.That(clone.Parameters, Is.EqualTo(query.Parameters).And.ContainKey(Dialect.Key));
            Assert.That(clone.Parameters.Keys, Has.None.StartsWith("@:").And.None.StartsWith("@$"));
            Assert.That(clone.GetParameterValue("since"), Is.EqualTo(2));
            Assert.That(clone.GetParameterValue("until"), Is.EqualTo(3));
            Assert.That(clone.ParameterList.Select(p => p.Name), Is.EqualTo(query.ParameterList.Select(p => p.Name)).And.Not.Empty);
        }
    }
}
