using SqlTools.Breakdowns.MySql;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: MySQL CALL statements, with their arguments by position.
/// </summary>
[TestFixture]
public class ProcedureBreakdownTests
{
    private const string CallFormat = "Could not parse procedure call. Expected format: CALL procedureName(value, ...)";

    [Test]
    public void Parse_SplitsTheArguments_NotAtCommasInStringsOrBrackets()
    {
        var call = ProcedureBreakdown.Parse("CALL sales.close_month(2024, 'a, b', CONCAT('x', ?), @total);");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("sales.close_month"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "2024", "'a, b'", "CONCAT('x', ?)", "@total" }));
            Assert.That(call.Parameters, Is.Empty);
            Assert.That(call.GetSql(includeSetupFinish: false), Is.EqualTo("CALL sales.close_month(2024, 'a, b', CONCAT('x', ?), @total)"));
        });
    }

    [Test]
    public void Parse_BacktickNameWithoutBrackets()
    {
        var call = ProcedureBreakdown.Parse("CALL `my proc`");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("`my proc`"));
            Assert.That(call.PositionalParameters, Is.Empty);
            Assert.That(call.GetSql(includeSetupFinish: false), Is.EqualTo("CALL `my proc`()"));
        });
    }

    [Test]
    public void Parse_QualifiedNameWithADoubledBacktick()
    {
        var call = ProcedureBreakdown.Parse("call db.`p``x`(1)");

        Assert.Multiple(() =>
        {
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("db.`p``x`"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "1" }));
        });
    }

    [Test]
    public void Parse_EmptyBrackets_HaveNoArguments() =>
        Assert.That(ProcedureBreakdown.Parse("CALL p()").PositionalParameters, Is.Empty);

    [Test]
    public void Parse_CommentsInTheArguments_AreLeftOut() =>
        Assert.That(ProcedureBreakdown.Parse("CALL p(1 # one\n, 2 /* two, too */)").PositionalParameters, Is.EqualTo(new[] { "1", "2" }));

    [Test]
    public void AddArgument_WritesItAfterTheOthers_AndNamedOnesByValue()
    {
        var call = new ProcedureBreakdown("p");
        call.AddArgument("1");
        call.AddArgument("?");
        call.AddParameter("x", "@out");

        Assert.That(call.GetSql(includeSetupFinish: false), Is.EqualTo("CALL p(1, ?, @out)"));
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void AddArgument_Blank_Throws(string? value) =>
        Assert.That(() => new ProcedureBreakdown().AddArgument(value!), Throws.InstanceOf<ArgumentException>());

    [TestCase("CALL")]
    [TestCase("CALL p(1) extra")]
    public void TryParse_NotACallItReads_Fails(string sql)
    {
        var parsed = ProcedureBreakdown.TryParse(sql, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo(CallFormat));
        });
    }

    [Test]
    public void TryParse_Exec_IsNotMySql()
    {
        var parsed = ProcedureBreakdown.TryParse("EXEC p", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Is.EqualTo("SQL statement must start with CALL."));
        });
    }
}
