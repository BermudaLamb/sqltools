using SqlTools.Breakdowns.BigQuery;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.BigQuery.Tests.BigQuery;

/// <summary>Formatting keeps strings and comments as written, and a clone is a full copy of its own (#240).</summary>
[TestFixture]
[Category("Unit")]
public class FormatAndCloneTests
{
    [TestCase(@"'it\'s  x'")]
    [TestCase(@"""it\""s  x""")]
    [TestCase(@"r'\d  x'")]
    [TestCase(@"""""""a "" b  c""""""")]
    [TestCase(@"'''it's  x'''")]
    public void GetFormattedSql_String_IsKeptAsWritten(string text)
    {
        // Set in code, because parsing some of these is a separate problem (#234).
        var query = new QueryBreakdown();
        query.SelectClause.Clause = "id";
        query.FromClause.Clause = "t";
        query.WhereClause.Clause = $"a = {text} and b = 1";

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain($"a = {text}").And.Contain("AND b = 1"));
    }

    [Test]
    public void GetFormattedSql_HashComment_StaysOnItsLine()
    {
        var query = QueryBreakdown.Parse("SELECT id FROM t WHERE # note, and more\n a = 1");

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain("# note, and more").And.Contain("a = 1"));
    }

    [Test]
    public void GetFormattedSql_NameWithDashes_IsKeptAsWritten()
    {
        var query = QueryBreakdown.Parse("SELECT id - 1 FROM my-project.sales.orders");

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain("my-project.sales.orders").And.Contain("id - 1"));
    }

    [Test]
    public void Clone_ParsedQuery_HasTheSameSqlAndParameters()
    {
        var query = QueryBreakdown.Parse("WITH c AS (SELECT id FROM t) SELECT id FROM c WHERE id = @a ORDER BY id");
        var clone = (QueryBreakdown)query.Clone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone.GetSql(), Is.EqualTo(query.GetSql()).And.Contain("WITH"));
            Assert.That(clone.RawSql, Is.EqualTo(query.RawSql));
            Assert.That(clone.ParameterList.Select(p => p.Name), Is.EqualTo(query.ParameterList.Select(p => p.Name)).And.Not.Empty);
            Assert.That(clone.Parameters, Is.EqualTo(query.Parameters));
        }
    }

    [Test]
    public void Clone_ParameterAddedToTheClone_IsNotInTheOriginal()
    {
        var query = new QueryBreakdown();
        query.AddParameter("a", 1);
        var before = query.Parameters.Keys.ToList();

        ((QueryBreakdown)query.Clone()).AddParameter("b", 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(query.Parameters.Keys, Is.EqualTo(before));
            Assert.That(query.ParameterList.Count(), Is.EqualTo(1));
        }
    }

    [Test]
    public void Clone_RecursiveCteAddedInCode_IsCopiedWhole()
    {
        var query = QueryBreakdown.Parse("SELECT n FROM c");
        query.AddWithClause(new WithClause("c", QueryBreakdown.Parse("SELECT 1 FROM t"))
        {
            IsRecursive = true,
            RecursiveQuery = QueryBreakdown.Parse("SELECT n + 1 FROM c WHERE n < 5"),
            ColumnList = ["n"],
        });
        var written = query.GetSql();
        var clone = (QueryBreakdown)query.Clone();
        Assert.That(clone.GetSql(), Is.EqualTo(written).And.Contain("UNION ALL"));

        ((QueryBreakdown)clone.WithClauses[0].RecursiveQuery!).WhereClause.Clause = "n < 9";
        clone.WithClauses[0].ColumnList!.Add("m");
        Assert.That(query.GetSql(), Is.EqualTo(written));
    }

    private static string[] Lines(string sql) => sql.Split('\n', StringSplitOptions.TrimEntries);
}
