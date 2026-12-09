using SqlTools.Markdown.Internal;

namespace SqlTools.Markdown.Tests.Common;

[TestFixture]
public class MarkdownTextHelpersTests
{
    [TestCase("abc", 5, "abc")]
    [TestCase("abcde", 5, "abcde")]
    [TestCase("abcdef", 5, "abcde...")]
    [TestCase("abcdef", 0, "...")]
    public void TruncateText(string text, int maxLength, string expected) =>
        Assert.That(MarkdownTextHelpers.TruncateText(text, maxLength), Is.EqualTo(expected));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("      ")]
    public void TruncateText_NullOrWhitespace_ComesBackUnchanged(string? text) =>
        Assert.That(MarkdownTextHelpers.TruncateText(text!, 2), Is.EqualTo(text));
}
