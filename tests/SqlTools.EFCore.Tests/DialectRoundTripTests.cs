using SqlTools.EFCore.Models;
using SqlTools.EFCore.Services;
using BigQueryQuery = SqlTools.Breakdowns.BigQuery.QueryBreakdown;
using MariaDbQuery = SqlTools.Breakdowns.MariaDb.QueryBreakdown;
using MySqlQuery = SqlTools.Breakdowns.MySql.QueryBreakdown;
using SqlServerQuery = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.EFCore.Tests;

/// <summary>
/// A saved query comes back in its own dialect, with the clauses only that dialect has (#239, finding 9).
/// </summary>
[TestFixture]
public class DialectRoundTripTests
{
    private readonly QueryBreakdownMapper _mapper = new();

    private static string OneLine(string sql) => string.Join(" ", sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private SqlServerQuery RoundTrip(SqlServerQuery query) => _mapper.MapToDomainModel(_mapper.MapToEntity(query));

    [Test]
    public void MySql_ComesBackAsMySql_WithItsLimit()
    {
        var query = MySqlQuery.Parse("SELECT a FROM t ORDER BY a LIMIT 5");

        var loaded = RoundTrip(query);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded, Is.TypeOf<MySqlQuery>());
            Assert.That(OneLine(loaded.GetSql()), Does.Contain("LIMIT 5").And.Not.Contain("FETCH"));
        }
    }

    [Test]
    public void BigQuery_KeepsItsQualifyClause()
    {
        var query = BigQueryQuery.Parse("SELECT a, b FROM t QUALIFY ROW_NUMBER() OVER (PARTITION BY a ORDER BY b) = 1");
        Assert.That(query.QualifyClause.Clause, Is.Not.Empty, "the parser should find the QUALIFY clause");

        var loaded = RoundTrip(query);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded, Is.TypeOf<BigQueryQuery>());
            Assert.That(((BigQueryQuery)loaded).QualifyClause.Clause, Is.EqualTo(query.QualifyClause.Clause));
            Assert.That(OneLine(loaded.GetSql()), Does.Contain("QUALIFY ROW_NUMBER()"));
        }
    }

    [Test]
    public void MariaDb_KeepsItsLockClause_AndItsComment()
    {
        var query = MariaDbQuery.Parse("SELECT a FROM t WHERE a = 1 FOR UPDATE");
        Assert.That(query.LockClause.Clause, Is.Not.Empty, "the parser should find the lock clause");
        query.LockClause.Comment = "-- held until commit";

        var loaded = (MariaDbQuery)RoundTrip(query);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded.LockClause.Clause, Is.EqualTo(query.LockClause.Clause));
            Assert.That(loaded.LockClause.Comment, Is.EqualTo("-- held until commit"));
        }
    }

    // #219: the other queries of a UNION have no column of their own, so they're kept with the dialect's clauses.
    [Test]
    public void SqlServer_KeepsTheQueriesAfterItsUnion()
    {
        const string Sql = "SELECT a FROM t WHERE a > 0 UNION ALL SELECT b FROM u WHERE b > 1";
        var query = SqlServerQuery.Parse(Sql);
        Assert.That(query.SetOperationClause.Clause, Is.Not.Empty, "the parser should find the UNION ALL");

        var loaded = RoundTrip(query);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded, Is.TypeOf<SqlServerQuery>());
            Assert.That(loaded.WhereClause.Clause, Is.EqualTo("a > 0"));
            Assert.That(loaded.SetOperationClause.Clause, Is.EqualTo(query.SetOperationClause.Clause));
            Assert.That(OneLine(loaded.GetSql()), Is.EqualTo(OneLine(query.GetSql())));
        }
    }

    [Test]
    public void MySql_KeepsTheQueriesAfterItsUnion_AndItsLimit()
    {
        var query = MySqlQuery.Parse("SELECT a FROM t UNION SELECT b FROM u ORDER BY a LIMIT 5");

        var loaded = RoundTrip(query);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded, Is.TypeOf<MySqlQuery>());
            Assert.That(loaded.SetOperationClause.Clause, Is.EqualTo(query.SetOperationClause.Clause).And.Not.Empty);
            Assert.That(OneLine(loaded.GetSql()), Is.EqualTo(OneLine(query.GetSql())));
        }
    }

    [Test]
    public void TheEntity_NamesTheTypeWithoutItsVersion()
    {
        var entity = _mapper.MapToEntity(new MySqlQuery());

        Assert.That(entity.BreakdownType, Is.EqualTo("SqlTools.Breakdowns.MySql.QueryBreakdown, SqlTools.MySql"));
    }

    [Test]
    public void SqlServer_HasNoDialectClauses()
    {
        var entity = _mapper.MapToEntity(SqlServerQuery.Parse("SELECT a FROM t WHERE a = 1"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(entity.DialectClausesJson, Is.Null);
            Assert.That(_mapper.MapToDomainModel(entity), Is.TypeOf<SqlServerQuery>());
        }
    }

    [Test]
    public void ARowSavedBeforeTheTypeWasKept_LoadsAsSqlServer()
    {
        var entity = new QueryBreakdownEntity { SelectClause = "a", FromClause = "t" };

        var loaded = _mapper.MapToDomainModel(entity);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(loaded, Is.TypeOf<SqlServerQuery>());
            Assert.That(loaded.FromClause.Clause, Is.EqualTo("t"));
        }
    }

    [TestCase("SqlTools.Breakdowns.Teradata.QueryBreakdown, SqlTools.Teradata", TestName = "{m}(a dialect that isn't loaded)")]
    [TestCase("System.String, System.Private.CoreLib", TestName = "{m}(a type that isn't a breakdown)")]
    public void AnUnknownType_FailsInsteadOfLoadingAsSqlServer(string typeName)
    {
        var entity = new QueryBreakdownEntity { SelectClause = "a", FromClause = "t", BreakdownType = typeName };

        var error = Assert.Throws<InvalidOperationException>(() => _mapper.MapToDomainModel(entity));

        Assert.That(error!.Message, Does.Contain(typeName));
    }

    [Test]
    public void ASavedClauseTheTypeNoLongerHas_IsIgnored()
    {
        var entity = _mapper.MapToEntity(MySqlQuery.Parse("SELECT a FROM t"));
        entity.DialectClausesJson = """{"NoSuchClause":["x",null]}""";

        Assert.That(() => _mapper.MapToDomainModel(entity), Throws.Nothing);
    }
}
