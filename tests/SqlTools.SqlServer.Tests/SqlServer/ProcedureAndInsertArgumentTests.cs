using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>
/// #142: EXEC keeps arguments given by position and splits only at top-level commas, and an INSERT
/// built from bracketed column names gives plain parameter names.
/// </summary>
[TestFixture]
public class ProcedureAndInsertArgumentTests
{
    private static readonly string NL = Environment.NewLine;

    [Test]
    public void Exec_PositionalArguments_AreKept()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.P 1, 2");

        Assert.Multiple(() =>
        {
            Assert.That(proc.PositionalParameters, Is.EqualTo(new[] { "1", "2" }));
            Assert.That(proc.Parameters, Is.Empty);
            Assert.That(proc.IsUsingParameters, Is.True);
            Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("EXEC dbo.P" + NL + "    1," + NL + "    2"));
        });
    }

    [Test]
    public void Exec_ACommaInAQuotedValue_StaysInTheValue()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.P @a = 'x,y'");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters, Has.Count.EqualTo(1));
            Assert.That(proc.Parameters["@a"], Is.EqualTo("'x,y'"));
        });
    }

    [Test]
    public void Exec_ACommaInAFunctionCall_StaysInTheValue()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.P @a = COALESCE(@x, 1), @b = 2");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters["@a"], Is.EqualTo("COALESCE(@x, 1)"));
            Assert.That(proc.Parameters["@b"], Is.EqualTo("2"));
        });
    }

    [Test]
    public void Exec_PositionalThenNamed_WritesThemInThatOrder()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.P 1, @b = 2");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("EXEC dbo.P" + NL + "    1," + NL + "    @b = 2"));
    }

    [Test]
    public void Insert_FromBracketedColumnNames_MakesPlainParameterNames()
    {
        var insert = new InsertBreakdown("Users", new List<string> { "[Name]", "[Order Date]", "Id" });

        Assert.Multiple(() =>
        {
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("[Name],[Order Date],[Id]"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo("@Name,@Order_Date,@Id"));
        });
    }
}
