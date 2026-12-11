using SqlTools.Breakdowns.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

[TestFixture]
public class ProcedureBreakdownTests
{
    private static readonly string NL = Environment.NewLine;

    // ---- Parse ----

    [Test]
    public void Parse_ExecWithNamedParameters_ReadsNameAndParameters()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.GetUser @Id = 5, @Name = 'Bob'");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.GetUser"));
            Assert.That(proc.Parameters, Has.Count.EqualTo(2));
            Assert.That(proc.Parameters["@Id"], Is.EqualTo("5"));
            Assert.That(proc.Parameters["@Name"], Is.EqualTo("'Bob'"));
            Assert.That(proc.IsUsingParameters, Is.True);
        });
    }

    [Test]
    public void Parse_ExecuteKeyword_IsAccepted()
    {
        var proc = ProcedureBreakdown.Parse("EXECUTE dbo.GetUser @Id = 5");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.GetUser"));
            Assert.That(proc.Parameters["@Id"], Is.EqualTo("5"));
        });
    }

    [Test]
    public void Parse_ExecWithoutParameters_HasNoParameters()
    {
        var proc = ProcedureBreakdown.Parse("exec dbo.Cleanup");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.Cleanup"));
            Assert.That(proc.Parameters, Is.Empty);
            Assert.That(proc.IsUsingParameters, Is.False);
        });
    }

    [Test]
    public void Parse_TrailingDropProcedure_IsAFinishClause()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.Temp @a = 1; DROP PROCEDURE dbo.Temp");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters["@a"], Is.EqualTo("1"));
            Assert.That(proc.FinishClauses, Is.EqualTo(new[] { "DROP PROCEDURE dbo.Temp" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => ProcedureBreakdown.Parse(sql));

    [Test]
    public void Parse_NotAnExec_ThrowsFormatExceptionNamingThePrefix()
    {
        var ex = Assert.Throws<FormatException>(() => ProcedureBreakdown.Parse("SELECT 1"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse EXEC statement: SQL statement must start with EXEC or EXECUTE."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidExec_ReturnsTrue()
    {
        var ok = ProcedureBreakdown.TryParse("EXEC dbo.Cleanup", out var proc);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.Cleanup"));
        });
    }

    [Test]
    public void TryParse_ExecWithoutAName_FailsWithTheExpectedFormat()
    {
        var ok = ProcedureBreakdown.TryParse("EXEC", out var proc, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(proc, Is.Null);
            Assert.That(error, Is.EqualTo("Could not parse EXEC statement. Expected format: EXEC procedureName [@param = value, ...]"));
        });
    }

    [Test]
    public void TryParse_Null_FailsWithoutThrowing()
    {
        var ok = ProcedureBreakdown.TryParse(null!, out var proc, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(proc, Is.Null);
            Assert.That(error, Is.EqualTo("SQL statement cannot be null or empty."));
        });
    }

    // ---- Constructors ----

    [Test]
    public void Constructor_Default_HasNoNameAndNoParameters()
    {
        var proc = new ProcedureBreakdown();

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.Empty);
            Assert.That(proc.Parameters, Is.Empty);
            Assert.That(proc.IsUsingParameters, Is.False);
        });
    }

    [Test]
    public void Constructor_WithName_TrimsAndExtractsComment()
    {
        var proc = new ProcedureBreakdown(" dbo.Load /* nightly */ ");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.Load"));
            Assert.That(proc.ProcedureName.Comment, Is.EqualTo("/* nightly */"));
        });
    }

    [Test]
    public void Constructor_WithNullParameters_UsesAnEmptyDictionary()
    {
        var proc = new ProcedureBreakdown("dbo.Load", null!);

        Assert.That(proc.Parameters, Is.Empty);
    }

    [Test]
    public void Constructor_WithParameters_KeepsThem()
    {
        var parameters = new Dictionary<string, string> { ["@Id"] = "1" };

        var proc = new ProcedureBreakdown("dbo.Load", parameters);

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters, Is.SameAs(parameters));
            Assert.That(proc.IsUsingParameters, Is.True);
        });
    }

    // ---- AddParameter ----

    [Test]
    public void AddParameter_NameWithoutAt_AddsTheAt()
    {
        var proc = new ProcedureBreakdown("dbo.Load");

        proc.AddParameter("Id", "1");
        proc.AddParameter("@Name", "'x'");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters.Keys, Is.EqualTo(new[] { "@Id", "@Name" }));
            Assert.That(proc.Parameters["@Id"], Is.EqualTo("1"));
            Assert.That(proc.Parameters["@Name"], Is.EqualTo("'x'"));
        });
    }

    [Test]
    public void AddParameter_SameNameTwice_KeepsTheLastValue()
    {
        var proc = new ProcedureBreakdown("dbo.Load");

        proc.AddParameter("Id", "1");
        proc.AddParameter("@Id", "2");

        Assert.Multiple(() =>
        {
            Assert.That(proc.Parameters, Has.Count.EqualTo(1));
            Assert.That(proc.Parameters["@Id"], Is.EqualTo("2"));
        });
    }

    [TestCase("")]
    [TestCase("  ")]
    public void AddParameter_BlankName_ThrowsArgumentNullException(string name)
    {
        var proc = new ProcedureBreakdown("dbo.Load");

        Assert.Throws<ArgumentNullException>(() => proc.AddParameter(name, "1"));
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_WithParameters_WritesOneParameterPerLine()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.GetUser @Id = 5, @Name = 'Bob'");

        var expected =
            "EXEC dbo.GetUser" + NL +
            "    @Id = 5," + NL +
            "    @Name = 'Bob'";

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo(expected));
    }

    [Test]
    public void GetSql_WithoutParameters_WritesJustTheName()
    {
        var proc = new ProcedureBreakdown("dbo.Cleanup");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("EXEC dbo.Cleanup"));
    }
}
