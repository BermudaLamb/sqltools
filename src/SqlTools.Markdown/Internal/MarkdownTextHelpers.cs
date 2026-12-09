namespace SqlTools.Markdown.Internal;

/// <summary>
/// Small text utilities shared by the Markdown generators.
/// Kept <c>internal</c> so they don't widen the public surface of this assembly.
/// </summary>
internal static class MarkdownTextHelpers
{
    /// <summary>
    /// Truncates a string to <paramref name="maxLength"/> characters, appending an ellipsis when truncated.
    /// Returns the input unchanged when null/whitespace or already short enough.
    /// </summary>
    public static string TruncateText(string text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length <= maxLength)
        {
            return text;
        }
        return string.Concat(text.AsSpan(0, maxLength), "...");
    }
}
