using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="SqlUtils.CountLineBreaks"/>: a Windows line break is one line break, not two (#224).
/// </summary>
[TestFixture]
public class CountLineBreaksTests
{
    [TestCase("", 0)]
    [TestCase("   ", 0)]
    [TestCase("\n", 1)]
    [TestCase("\r\n", 1)]
    [TestCase("\r", 1)]
    [TestCase("\r\n       ", 1)]
    [TestCase("\r\n\r\n", 2)]
    [TestCase("\n\n", 2)]
    [TestCase("\r\r\n", 2)]
    [TestCase("\n\r", 2)]
    [TestCase(" \r\n \n \r ", 3)]
    public void CountsEachLineBreakOnce(string text, int expected)
    {
        Assert.That(SqlUtils.CountLineBreaks(text), Is.EqualTo(expected));
    }

    [Test]
    public void NoText_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => SqlUtils.CountLineBreaks(null!));
    }
}
