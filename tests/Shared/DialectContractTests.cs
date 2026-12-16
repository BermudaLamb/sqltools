using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Expressions;

namespace SqlTools.Shared.Tests;

/// <summary>
/// What every dialect's query does when it's used through the base type (#244): the same as on its own type. Each
/// dialect's test project has a class that derives from this one.
/// </summary>
[Category("Unit")]
public abstract class DialectContractTests
{
    /// <summary>A new query of the dialect.</summary>
    protected abstract QueryBreakdown Create();

    /// <summary>The column id of table t, as the dialect writes it.</summary>
    protected abstract string Column { get; }

    /// <summary>The parameter since, as the dialect writes it in SQL and keys it.</summary>
    protected abstract string Parameter { get; }

    /// <summary>The parameter's key, when it isn't what the SQL has.</summary>
    protected virtual string Key => Parameter;

    /// <summary>A page of five rows, as the dialect writes it.</summary>
    protected virtual string FiveRows => "LIMIT 5";

    private static GenericColumnExpression Id => new("id", "t");

    [Test]
    public void AddExpressions_ThroughTheBaseType_AreWrittenInTheDialect()
    {
        var query = Create();
        query.AddSelectExpression(Id);
        query.AddSelectExpression(Id);
        query.AddWhereExpression(Id == new ParameterExpression("since"));
        query.AddGroupByExpression(Id);
        query.AddHavingExpression(Id == new ParameterExpression("since"));
        query.AddOrderByExpression(Id);
        query.AddOrderByExpression(Id, SortDirection.Descending);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.SelectClause.Clause, Is.EqualTo($"{Column}, {Column}"));
            Assert.That(query.WhereClause.Clause, Does.Contain(Column).And.Contain(Parameter));
            Assert.That(query.GroupByClause.Clause, Is.EqualTo(Column));
            Assert.That(query.HavingClause.Clause, Does.Contain(Column).And.Contain(Parameter));
            Assert.That(query.OrderByClause.Clause, Is.EqualTo($"{Column}, {Column} DESC"));
        }
    }

    [Test]
    public void SetParameterValue_AfterAddParameter_ReplacesItsValue()
    {
        var query = Create();
        query.AddParameter("since", 1);
        query.SetParameterValue("since", 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.Parameters, Does.ContainKey(Key));
            Assert.That(query.Parameters.Values, Is.All.EqualTo(2));
            Assert.That(query.Parameters.Keys, Has.None.StartsWith("@:").And.None.StartsWith("@$"));
            Assert.That(query.ParameterList.ToList(), Has.Count.EqualTo(1));
            Assert.That(query.GetParameterValue("since"), Is.EqualTo(2));
        }
    }

    [Test]
    public void MergeWith_AQueryOfTheDialect_KeepsItsParameterNames()
    {
        var other = Create();
        other.FromClause.Clause = "u";
        other.AddParameter("since", 1);
        var query = Create();
        query.MergeWith(other);

        Assert.That(query.Parameters, Is.EquivalentTo(other.Parameters));
    }

    [Test]
    public void MergeWith_AParameterWithNoValueThere_KeepsItsValueHere()
    {
        var query = Create();
        query.AddParameter("since", 1);
        var other = Create();
        other.AddParameter("since", null!);

        query.MergeWith(other);

        Assert.That(query.GetParameterValue("since"), Is.EqualTo(1));
    }

    [Test]
    public void AddWhereClause_Text_FindsTheDialectsParameter()
    {
        var query = Create();
        query.AddWhereClause($"a = {Parameter} /* why */");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.WhereClause.Clause, Is.EqualTo($"a = {Parameter}"));
            Assert.That(query.WhereClause.Comment, Does.Contain("why"));
            Assert.That(query.Parameters.Keys, Is.EqualTo(new[] { Parameter }));
        }
    }

    [Test]
    public void AddWithClause_Text_IsReadInTheDialect()
    {
        var query = Create();
        query.SelectClause.Clause = "id";
        query.FromClause.Clause = "c";
        query.AddWithClause("c", $"SELECT id FROM t ORDER BY id {FiveRows}");

        Assert.That(OneLine(query.GetSql()), Does.Contain($"ORDER BY id {FiveRows}"));
    }

    [Test]
    public void Clauses_SetFromText_AreWrittenLikeTheirClauseText()
    {
        var query = Create();
        query.SelectClause = "a, b";
        query.FromClause = "t";
        query.WhereClause = "a = 1";
        query.GroupByClause = "a, b";
        query.HavingClause = "COUNT(*) > 1";
        query.OrderByClause = "a, b DESC";
        query.OffsetClause = "10";
        query.FetchClause = "5";

        var other = Create();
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

    private static string OneLine(string sql) => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
