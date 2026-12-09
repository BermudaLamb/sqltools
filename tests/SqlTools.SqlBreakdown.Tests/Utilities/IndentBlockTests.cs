using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="SqlUtils.IndentBlock"/>: every line of a clause body under its keyword (#61).
/// </summary>
[TestFixture]
public class IndentBlockTests
{
    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    [Test]
    public void ASingleLine_ComesBackAsBefore()
    {
        Assert.That(SqlUtils.IndentBlock("dbo.Customers c", "     "), Is.EqualTo("     dbo.Customers c"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void NoText_IsJustTheIndent(string? text)
    {
        Assert.That(SqlUtils.IndentBlock(text, "    "), Is.EqualTo("    "));
    }

    [Test]
    public void EveryLine_IsIndented_WhenTheContinuationLinesHaveNone()
    {
        var text = "c.CustomerId,\nc.Name,\nCOUNT(o.OrderId) AS OrderCount";

        Assert.That(
            SqlUtils.IndentBlock(text, "     "),
            Is.EqualTo(Lines("     c.CustomerId,", "     c.Name,", "     COUNT(o.OrderId) AS OrderCount")));
    }

    [Test]
    public void ContinuationLines_LineUpUnderTheFirst_WhenTheSourceAlignedThem()
    {
        // As typed after "SELECT ": the continuation lines sit seven spaces in.
        var text = "c.CustomerId,\r\n       c.Name,\r\n       SUM(o.Total) AS Revenue";

        Assert.That(
            SqlUtils.IndentBlock(text, "     "),
            Is.EqualTo(Lines("     c.CustomerId,", "     c.Name,", "     SUM(o.Total) AS Revenue")));
    }

    [Test]
    public void NestedLines_KeepTheirShape()
    {
        var text = "c.Name,\n    CASE\n        WHEN o.Total > 1000 THEN 'big'\n        ELSE 'small'\n    END AS Size";

        Assert.That(
            SqlUtils.IndentBlock(text, "     "),
            Is.EqualTo(Lines(
                "     c.Name,",
                "     CASE",
                "         WHEN o.Total > 1000 THEN 'big'",
                "         ELSE 'small'",
                "     END AS Size")));
    }

    [Test]
    public void BlankLines_StayBlank_AndTrailingSpacesGo()
    {
        var text = "a,   \n\n   b";

        Assert.That(SqlUtils.IndentBlock(text, "  "), Is.EqualTo(Lines("  a,", string.Empty, "  b")));
    }
}
