using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>
/// #142: a CALL with arguments given by position is written back as it was, and an INSERT built
/// from column names uses Snowflake's plain names rather than SQL Server's brackets.
/// </summary>
[TestFixture]
public class ProcedureAndInsertArgumentTests
{
    [Test]
    public void Call_PositionalArguments_AreWrittenBackAsTheyWere()
    {
        var proc = ProcedureBreakdown.Parse("CALL p(1, 'a')");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL p(1, 'a')"));
    }

    [Test]
    public void Call_ACommaInAQuotedValue_StaysInTheValue()
    {
        var proc = ProcedureBreakdown.Parse("CALL p(a => 'x,y', b => 2)");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters["@a"], Is.EqualTo("'x,y'"));
            Assert.That(proc.Parameters["@b"], Is.EqualTo("2"));
            Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL p(a => 'x,y', b => 2)"));
        });
    }

    [Test]
    public void Insert_FromColumnNames_UsesPlainNames()
    {
        var insert = new InsertBreakdown("users", new List<string> { "id", "[name]" });

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id,name"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo(":id,:name"));
        });
    }
}
