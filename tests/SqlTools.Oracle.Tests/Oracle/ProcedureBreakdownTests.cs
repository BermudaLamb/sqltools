using SqlTools.Breakdowns.Oracle;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: Oracle procedure calls, with EXEC, EXECUTE or CALL, and named arguments written <c>name =&gt; value</c>.
/// </summary>
[TestFixture]
public class ProcedureBreakdownTests
{
    [Test]
    public void Parse_Exec_PositionalAndNamedArguments()
    {
        var call = ProcedureBreakdown.Parse(
            "EXEC hr.pkg_payroll.raise_salary(101, p_percent => 10, p_reason => 'Annual, merit');");

        Assert.Multiple(() =>
        {
            Assert.That(call.Keyword, Is.EqualTo("EXEC"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("hr.pkg_payroll.raise_salary"));
            Assert.That(call.PositionalParameters, Is.EqualTo(new[] { "101" }));
            Assert.That(call.Parameters, Has.Count.EqualTo(2));
            Assert.That(call.Parameters["p_percent"], Is.EqualTo("10"));
            Assert.That(call.Parameters["p_reason"], Is.EqualTo("'Annual, merit'"));
            Assert.That(
                call.GetSql().Trim(),
                Is.EqualTo("EXEC hr.pkg_payroll.raise_salary(101, p_percent => 10, p_reason => 'Annual, merit')"));
        });
    }

    [Test]
    public void Parse_Call_NamedArgument()
    {
        var call = ProcedureBreakdown.Parse("call archive_orders(p_before => DATE '2024-01-01')");

        Assert.Multiple(() =>
        {
            Assert.That(call.Keyword, Is.EqualTo("CALL"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("archive_orders"));
            Assert.That(call.PositionalParameters, Is.Empty);
            Assert.That(call.Parameters["p_before"], Is.EqualTo("DATE '2024-01-01'"));
            Assert.That(call.GetSql().Trim(), Is.EqualTo("CALL archive_orders(p_before => DATE '2024-01-01')"));
        });
    }

    [Test]
    public void Parse_ExecuteWithoutArguments_IsWrittenWithBrackets()
    {
        var call = ProcedureBreakdown.Parse("EXECUTE refresh_stats");

        Assert.Multiple(() =>
        {
            Assert.That(call.Keyword, Is.EqualTo("EXECUTE"));
            Assert.That(call.ProcedureName.Clause, Is.EqualTo("refresh_stats"));
            Assert.That(call.IsUsingParameters, Is.False);
            Assert.That(call.GetSql().Trim(), Is.EqualTo("EXECUTE refresh_stats()"));
        });
    }

    [Test]
    public void AddParameter_DropsThePrefix_AndWritesTheArrow()
    {
        var call = new ProcedureBreakdown("purge_queue");

        call.AddParameter("@p_days", "30");

        Assert.Multiple(() =>
        {
            Assert.That(call.Parameters.Keys, Is.EqualTo(new[] { "p_days" }));
            Assert.That(call.GetSql().Trim(), Is.EqualTo("CALL purge_queue(p_days => 30)"));
        });
    }

    [Test]
    public void TryParse_NotACall_Fails() =>
        Assert.That(ProcedureBreakdown.TryParse("SELECT 1 FROM dual", out _, out _), Is.False);
}
