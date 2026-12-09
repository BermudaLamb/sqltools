using System.Text;
using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Extensions;

/// <summary>
/// Provides an extended StringBuilder with additional formatting and manipulation capabilities.
/// </summary>
public class StringBuilderEx
{
    private static readonly Regex AppendFormatExRegex = new Regex(
        @"\{(?<Index>.*?)(?<Comment>!.*?)?\}",
        RegexOptions.Compiled | RegexOptions.IgnoreCase, RegexDefaults.MatchTimeout);

    private readonly StringBuilder _innerStringBuilder;

    /// <summary>
    /// Gets the inner StringBuilder instance.
    /// </summary>
    public StringBuilder StringBuilder => _innerStringBuilder;

    /// <summary>
    /// Initializes a new instance of the <see cref="StringBuilderEx"/> class.
    /// </summary>
    public StringBuilderEx()
    {
        _innerStringBuilder = new StringBuilder();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StringBuilderEx"/> class with the specified StringBuilder.
    /// </summary>
    /// <param name="stringBuilder">The StringBuilder to wrap.</param>
    public StringBuilderEx(StringBuilder stringBuilder)
    {
        _innerStringBuilder = stringBuilder;
    }

    /// <summary>
    /// Appends a formatted string with support for commented placeholders (e.g., {0!comment}).
    /// Comments in placeholders are removed before formatting.
    /// </summary>
    /// <param name="format">The format string.</param>
    /// <param name="values">The values to format.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx AppendFormatEx(string format, params string[] values)
    {
        string formatWithoutComments = AppendFormatExRegex.Replace(format, "{${Index}}");
        StringBuilder.AppendFormat(FixString(formatWithoutComments), values);
        return this;
    }

    /// <summary>
    /// Appends a formatted string to the StringBuilder.
    /// </summary>
    /// <param name="format">The format string.</param>
    /// <param name="values">The values to format.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx AppendFormat(string format, params string[] values)
    {
        StringBuilder.AppendFormat(FixString(format), values);
        return this;
    }

    /// <summary>
    /// Appends a formatted string followed by a line terminator to the StringBuilder.
    /// </summary>
    /// <param name="format">The format string.</param>
    /// <param name="values">The values to format.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx AppendFormatLine(string format, params string[] values)
    {
        StringBuilder.AppendFormat(FixString(format) + Environment.NewLine, values);
        return this;
    }

    /// <summary>
    /// Fixes escape sequences in the string by replacing \t with tab and \n with newline.
    /// </summary>
    /// <param name="value">The string to fix.</param>
    /// <returns>The fixed string.</returns>
    private static string FixString(string value)
    {
        string output = value.Replace("\\t", "\t");
        output = output.Replace("\\n", Environment.NewLine);
        return output;
    }

    /// <summary>
    /// Appends a string to the StringBuilder.
    /// </summary>
    /// <param name="value">The string to append.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx Append(string value)
    {
        StringBuilder.Append(FixString(value));
        return this;
    }

    /// <summary>
    /// Appends a string followed by a line terminator to the StringBuilder.
    /// </summary>
    /// <param name="value">The string to append.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx AppendLine(string value)
    {
        StringBuilder.AppendLine(FixString(value));
        return this;
    }

    /// <summary>
    /// Appends a line terminator to the StringBuilder.
    /// </summary>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx AppendLine()
    {
        StringBuilder.AppendLine();
        return this;
    }

    /// <summary>
    /// Converts the StringBuilder content to a string.
    /// </summary>
    /// <returns>The string representation of the StringBuilder content.</returns>
    public override string ToString()
    {
        return _innerStringBuilder.ToString();
    }

    /// <summary>
    /// Removes the last character from the StringBuilder.
    /// </summary>
    public void Backspace()
    {
        if (_innerStringBuilder.Length > 0)
        {
            _innerStringBuilder.Remove(_innerStringBuilder.Length - 1, 1);
        }
    }

    /// <summary>
    /// Removes the specified suffix from the end of the StringBuilder if it exists.
    /// </summary>
    /// <param name="suffix">The suffix to remove.</param>
    /// <returns>The current instance for method chaining.</returns>
    public StringBuilderEx BackspaceIf(string suffix)
    {
        string fixedSuffix = FixString(suffix);

        if (_innerStringBuilder.Length < fixedSuffix.Length)
        {
            return this;
        }

        string currentContent = _innerStringBuilder.ToString();
        if (currentContent.EndsWith(fixedSuffix))
        {
            _innerStringBuilder.Remove(_innerStringBuilder.Length - fixedSuffix.Length, fixedSuffix.Length);
        }

        return this;
    }

    /// <summary>
    /// Gets the length of the StringBuilder.
    /// </summary>
    /// <returns>The length of the StringBuilder content.</returns>
    public int Length()
    {
        return _innerStringBuilder.Length;
    }
}

