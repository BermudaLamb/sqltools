using SqlTools.SqlBreakdown.Extensions;

namespace SqlTools.SqlBreakdown.Tests.Extensions;

// TakeInner is obsolete (#118), and CS0618 fails the build; these tests cover it on purpose.
#pragma warning disable CS0618

[TestFixture]
public class StringExtensionsTests
{
    #region TakeInner Tests

    [Test]
    public void TakeInner_TrimZero_ReturnsWholeString()
    {
        // Act
        var result = "(Test)".TakeInner(0);

        // Assert
        Assert.That(result, Is.EqualTo("(Test)"));
    }

    [Test]
    public void TakeInner_TrimOne_RemovesOneCharacterFromEachEnd()
    {
        // Act
        var result = "(Test)".TakeInner(1);

        // Assert
        Assert.That(result, Is.EqualTo("Test"));
    }

    [Test]
    public void TakeInner_TrimTwo_RemovesTwoCharactersFromEachEnd()
    {
        // Act
        var result = "[(Test)]".TakeInner(2);

        // Assert
        Assert.That(result, Is.EqualTo("Test"));
    }

    [TestCase("abc", 2)]
    [TestCase("abcd", 2)]
    [TestCase("", 1)]
    public void TakeInner_StringNoLongerThanBothTrims_ReturnsEmpty(string value, int trimLength)
    {
        // Act
        var result = value.TakeInner(trimLength);

        // Assert
        Assert.That(result, Is.Empty);
    }

    [Test]
    public void TakeInner_NegativeTrim_Throws()
    {
        // Act & Assert
        Assert.That(() => "(Test)".TakeInner(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    #endregion
}

#pragma warning restore CS0618
