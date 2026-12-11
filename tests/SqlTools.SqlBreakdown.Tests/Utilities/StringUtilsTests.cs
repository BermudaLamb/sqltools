using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="StringUtils.GetHashCode32Bit"/> (#136): the hard-coded 32-bit hashes, and the formula for other characters.
/// </summary>
[TestFixture]
public class StringUtilsTests
{
    [TestCase('a', -842352705)]
    [TestCase('z', -842352730)]
    [TestCase('A', -842352673)]
    [TestCase('Z', -842352698)]
    [TestCase('0', -842352768)]
    [TestCase('9', -842352759)]
    [TestCase(' ', -842352737)]
    [TestCase('-', -842352782)]
    public void GetHashCode32Bit_KnownCharacter_ReturnsTheHardCodedHash(char c, int expected)
    {
        Assert.That(StringUtils.GetHashCode32Bit(c), Is.EqualTo(expected));
    }

    [Test]
    public void GetHashCode32Bit_OtherCharacter_SubtractsItsCodeFromTheBase()
    {
        // '!' is 33, so -842352737 - 33.
        Assert.That(StringUtils.GetHashCode32Bit('!'), Is.EqualTo(-842352770));
    }
}
