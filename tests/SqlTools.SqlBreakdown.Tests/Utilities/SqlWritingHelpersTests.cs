using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>Joining comments, ending statements, and indenting around strings (#230).</summary>
[TestFixture]
[Category("Unit")]
public class SqlWritingHelpersTests
{
    private static readonly string NewLine = Environment.NewLine;

    [TestCase(new[] { "-- a", "/* b */" }, "-- a\n/* b */")]
    [TestCase(new[] { "-- a", "-- b" }, "-- a\n-- b")]
    [TestCase(new[] { "# a", "# b" }, "# a\n# b")]
    [TestCase(new[] { "/* a */", "-- b" }, "/* a */ -- b")]
    [TestCase(new[] { "/* a -- */", "/* b */" }, "/* a -- */ /* b */")]
    [TestCase(new[] { "-- a", "added later" }, "-- a added later")]
    [TestCase(new[] { "a", null, " ", "b" }, "a b")]
    [TestCase(new string[0], null)]
    public void JoinComments_PutsALineBreakOnlyAfterALineComment(string?[] comments, string? expected)
        => Assert.That(SqlUtils.JoinComments(comments), Is.EqualTo(expected));

    [TestCase("DROP TABLE t", "DROP TABLE t;")]
    [TestCase("DROP TABLE #t \n", "DROP TABLE #t;")]
    [TestCase("DROP TABLE t;", "DROP TABLE t;")]
    [TestCase("SELECT '-- a'", "SELECT '-- a';")]
    [TestCase("  ", "")]
    [TestCase(null, "")]
    public void TerminateStatement_EndsWithOneSemicolon(string? sql, string expected)
        => Assert.That(SqlUtils.TerminateStatement(sql), Is.EqualTo(expected));

    [TestCase("SELECT 1 -- a;", SqlTextRules.None)]
    [TestCase("SELECT 1 # a", SqlTextRules.HashComments)]
    public void TerminateStatement_AfterALineComment_GoesOnItsOwnLine(string sql, SqlTextRules rules)
        => Assert.That(SqlUtils.TerminateStatement(sql, rules), Is.EqualTo($"{sql}{NewLine};"));

    [TestCase("a = '@x' AND b = @y -- @z", "a =      AND b = @y      ")]
    [TestCase("[@a] + \"@b\" /* @c */ + @d", "     +               + @d")]
    public void CodeOnly_BlanksStringsNamesAndComments(string sql, string expected)
        => Assert.That(SqlUtils.CodeOnly(sql), Is.EqualTo(expected));

    [TestCase(@"'C:\'", SqlTextRules.None)]
    [TestCase(@"'it\'s'", SqlTextRules.BackslashEscapes)]
    [TestCase("[it's]", SqlTextRules.None)]
    [TestCase("ARRAY['it]''s']", SqlTextRules.None)]
    [TestCase("-- it's", SqlTextRules.None)]
    [TestCase("# it's", SqlTextRules.HashComments)]
    public void IndentBlock_AfterAQuoteOrComment_StillIndentsTheNextLine(string first, SqlTextRules rules)
        => Assert.That(SqlUtils.IndentBlock($"{first}\nb", "  ", rules), Is.EqualTo($"  {first}{NewLine}  b"));

    [Test]
    public void IndentBlock_LinesInsideAString_StayAsTheyAre()
        => Assert.That(
            SqlUtils.IndentBlock("a = 'x \n y'\n  AND b = 1", "    "),
            Is.EqualTo($"    a = 'x \n y'{NewLine}    AND b = 1"));
}
