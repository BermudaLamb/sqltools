using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

[TestFixture]
public class ProcedureBreakdownTests
{
    // ---- Parse (Snowflake) ----

    [Test]
    public void Parse_CallWithNamedArguments_ReadsNameAndParameters()
    {
        var proc = ProcedureBreakdown.Parse("CALL my_proc(a => 1, b => 'x')");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
            Assert.That(proc.Parameters, Has.Count.EqualTo(2));
            Assert.That(proc.Parameters["@a"], Is.EqualTo("1"));
            Assert.That(proc.Parameters["@b"], Is.EqualTo("'x'"));
            Assert.That(proc.IsUsingParameters, Is.True);
        });
    }

    [Test]
    public void Parse_CallWithPositionalArguments_KeepsThemPositional()
    {
        var proc = ProcedureBreakdown.Parse("CALL my_db.public.load(1, 'abc')");

        // #142: they were named @param1 and @param2, and written back as param1 => 1.
        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_db.public.load"));
            Assert.That(proc.Parameters, Is.Empty);
            Assert.That(proc.PositionalParameters, Is.EqualTo(new[] { "1", "'abc'" }));
            Assert.That(proc.IsUsingParameters, Is.True);
        });
    }

    [TestCase("CALL my_proc()")]
    [TestCase("CALL my_proc")]
    [TestCase("call my_proc ( )")]
    public void Parse_CallWithoutArguments_HasNoParameters(string sql)
    {
        var proc = ProcedureBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
            Assert.That(proc.Parameters, Is.Empty);
            Assert.That(proc.IsUsingParameters, Is.False);
        });
    }

    [Test]
    public void Parse_ExecKeyword_IsAccepted()
    {
        var proc = ProcedureBreakdown.Parse("EXEC my_proc(x => 2)");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
            Assert.That(proc.Parameters["@x"], Is.EqualTo("2"));
        });
    }

    [Test]
    public void Parse_TrailingDropTable_IsAFinishClause()
    {
        var proc = ProcedureBreakdown.Parse("CALL my_proc(); DROP TABLE tmp");

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
            Assert.That(proc.FinishClauses, Is.EqualTo(new[] { "DROP TABLE tmp" }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Parse_EmptySql_ThrowsArgumentNullException(string sql) =>
        Assert.Throws<ArgumentNullException>(() => ProcedureBreakdown.Parse(sql));

    [Test]
    public void Parse_NotACall_ThrowsFormatExceptionNamingThePrefixes()
    {
        var ex = Assert.Throws<FormatException>(() => ProcedureBreakdown.Parse("SELECT 1"));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse CALL statement: SQL statement must start with CALL, EXEC, or EXECUTE."));
    }

    [Test]
    public void TryParse_CallWithoutAName_FailsWithTheExpectedFormat()
    {
        var ok = ProcedureBreakdown.TryParse("CALL", out var proc, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(proc, Is.Null);
            Assert.That(error, Is.EqualTo("Could not parse CALL statement. Expected format: CALL procedureName(param => value, ...)"));
        });
    }

    // ---- Parse (T-SQL mode) ----

    [Test]
    public void Parse_MicrosoftSql_ReadsExecParameters()
    {
        var proc = ProcedureBreakdown.Parse("EXEC dbo.GetUser @Id = 5", isMicrosoftSql: true);

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("dbo.GetUser"));
            Assert.That(proc.Parameters["@Id"], Is.EqualTo("5"));
            Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL dbo.GetUser(Id => 5)"));
        });
    }

    [Test]
    public void Parse_MicrosoftSql_NotAnExec_ThrowsFormatExceptionNamingExec()
    {
        var ex = Assert.Throws<FormatException>(() => ProcedureBreakdown.Parse("CALL my_proc()", isMicrosoftSql: true));

        Assert.That(ex?.Message, Is.EqualTo("Failed to parse EXEC statement: SQL statement must start with EXEC or EXECUTE."));
    }

    // ---- TryParse ----

    [Test]
    public void TryParse_ValidCall_ReturnsTrue()
    {
        var ok = ProcedureBreakdown.TryParse("CALL my_proc()", out var proc);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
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

    [TestCase(false)]
    [TestCase(true)]
    public void Constructor_WithName_TrimsAndExtractsComment(bool isMicrosoftSql)
    {
        var proc = new ProcedureBreakdown(" my_proc -- nightly", isMicrosoftSql);

        Assert.Multiple(() =>
        {
            Assert.That(proc.ProcedureName.Clause, Is.EqualTo("my_proc"));
            Assert.That(proc.ProcedureName.Comment, Is.EqualTo("-- nightly"));
            Assert.That(proc.Parameters, Is.Empty);
        });
    }

    [Test]
    public void Constructor_WithNullParameters_UsesAnEmptyDictionary()
    {
        var proc = new ProcedureBreakdown("my_proc", null!, isMicrosoftSql: false);

        Assert.That(proc.Parameters, Is.Empty);
    }

    // ---- GetSql ----

    [Test]
    public void GetSql_NamedArguments_WritesACallWithArrows()
    {
        var proc = ProcedureBreakdown.Parse("CALL my_proc(a => 1, b => 'x')");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL my_proc(a => 1, b => 'x')"));
    }

    [Test]
    public void GetSql_WithoutParameters_WritesEmptyParentheses()
    {
        var proc = new ProcedureBreakdown("my_proc");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL my_proc()"));
    }

    [Test]
    public void GetSql_AfterAddParameter_DropsTheAtSign()
    {
        var proc = new ProcedureBreakdown("my_proc", new Dictionary<string, string> { ["@a"] = "1" });
        proc.AddParameter("b", "'two'");

        Assert.That(proc.GetSql(includeSetupFinish: false), Is.EqualTo("CALL my_proc(a => 1, b => 'two')"));
    }
}
