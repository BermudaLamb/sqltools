using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.DialectTests;

/// <summary>Formatting keeps strings and comments as written, and a clone is a full copy of its own (#240).</summary>
/// <typeparam name="TDialect">The dialect tested.</typeparam>
public abstract class FormatAndCloneTests<TDialect> : DialectFixture<TDialect>
    where TDialect : Dialect, new()
{
    /// <summary>The dialect's strings and quoted names.</summary>
    public static IEnumerable<string> Strings => Dialect.Strings;

    [TestCaseSource(nameof(Strings))]
    public void GetFormattedSql_String_IsKeptAsWritten(string text)
    {
        // Set in code, because parsing some of these is a separate problem (#234).
        var query = SelectIdFromT();
        query.WhereClause = $"a = {text} and b = 1";

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain($"a = {text}").And.Contain("AND b = 1"));
    }

    [Test]
    public void Clone_ParsedQuery_HasTheSameSqlAndParameters()
    {
        var query = Dialect.Parse($"WITH c AS (SELECT id FROM t) SELECT id FROM c WHERE id = {Dialect.Parameter} ORDER BY id");
        var clone = (QueryBreakdown)query.Clone();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(clone, Is.TypeOf(query.GetType()));
            Assert.That(clone.GetSql(), Is.EqualTo(query.GetSql()).And.Contain("WITH"));
            Assert.That(clone.RawSql, Is.EqualTo(query.RawSql));
            Assert.That(clone.ParameterList.Select(p => p.Name), Is.EqualTo(query.ParameterList.Select(p => p.Name)).And.Not.Empty);
            Assert.That(clone.Parameters, Is.EqualTo(query.Parameters));
        }
    }

    [Test]
    public void Clone_ParameterAddedToTheClone_IsNotInTheOriginal()
    {
        var query = Dialect.Create();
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
        var query = Dialect.Parse("SELECT n FROM c");
        query.AddWithClause(new WithClause("c", Dialect.Parse("SELECT 1 FROM t"))
        {
            IsRecursive = true,
            RecursiveQuery = Dialect.Parse("SELECT n + 1 FROM c WHERE n < 5"),
            ColumnList = ["n"],
        });
        var written = query.GetSql();
        var clone = (QueryBreakdown)query.Clone();
        Assert.That(clone.GetSql(), Is.EqualTo(written).And.Contain("UNION ALL"));

        ((QueryBreakdown)clone.WithClauses[0].RecursiveQuery!).WhereClause.Clause = "n < 9";
        clone.WithClauses[0].ColumnList!.Add("m");
        Assert.That(query.GetSql(), Is.EqualTo(written));
    }
}
