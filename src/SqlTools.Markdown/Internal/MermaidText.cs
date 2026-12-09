namespace SqlTools.Markdown.Internal;

/// <summary>
/// Escapes text for a quoted Mermaid label (<c>Node["…"]</c>).
/// </summary>
/// <remarks>
/// Mermaid has its own entity form, <c>#name;</c> or <c>#code;</c> with no <c>&amp;</c>, and doesn't
/// decode HTML entities such as <c>&amp;#40;</c> in labels. Inside quotes, brackets, braces and
/// parentheses need no escaping, so only these are escaped:
/// <list type="bullet">
/// <item><description><c>#</c>, so text like <c>#temp;</c> isn't read as an entity;</description></item>
/// <item><description><c>"</c>, which would end the label;</description></item>
/// <item><description><c>&lt;</c> and <c>&gt;</c>, which Mermaid would read as HTML.</description></item>
/// </list>
/// Callers add their own <c>&lt;br/&gt;</c> line breaks around the escaped text.
/// </remarks>
internal static class MermaidText
{
    public static string EscapeLabel(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return text
            .Replace("#", "#35;")
            .Replace("\"", "#quot;")
            .Replace("<", "#lt;")
            .Replace(">", "#gt;");
    }
}
