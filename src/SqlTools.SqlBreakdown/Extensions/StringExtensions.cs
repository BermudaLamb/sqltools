using System.Text.RegularExpressions;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Extensions;

/// <summary>
/// Extension methods for string manipulation commonly used in SQL operations.
/// </summary>
public static class StringExtensions
{
    /// <summary>
    /// Trims the specified number of characters from the beginning and end of the string.
    /// For instance, if <paramref name="trimLength"/> is 1 and the string is "(Test)", the return value would be "Test".
    /// </summary>
    /// <param name="value">The string to trim.</param>
    /// <param name="trimLength">The number of characters to trim from each end.</param>
    /// <returns>
    /// The string without its first and last <paramref name="trimLength"/> characters,
    /// or an empty string when it is shorter than twice <paramref name="trimLength"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="trimLength"/> is negative.</exception>
    [Obsolete("Use a range instead: value[trimLength..^trimLength].")]
    public static string TakeInner(this string value, int trimLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trimLength);

        // Written without trimLength * 2, which can overflow.
        if (value.Length - trimLength <= trimLength)
        {
            return string.Empty;
        }

        return value[trimLength..^trimLength];
    }

    /// <summary>
    /// Returns the string value (identity function).
    /// </summary>
    /// <param name="value">The string.</param>
    /// <returns>The same string.</returns>
    [Obsolete("Use the string itself; this method returns it unchanged.")]
    public static string Value(this string value) => value;

    /// <summary>
    /// Determines whether the string is null.
    /// </summary>
    /// <param name="value">The string to check.</param>
    /// <returns>true if the string is null; otherwise, false.</returns>
    [Obsolete("Use 'value is null' instead.")]
    public static bool IsNull(this string value) => value is null;

    /// <summary>
    /// Returns the leftmost characters from a string.
    /// </summary>
    /// <param name="value">The string.</param>
    /// <param name="charCount">The number of characters to return.</param>
    /// <returns>The leftmost characters.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="charCount"/> is negative.</exception>
    public static string Left(this string value, int charCount)
    {
        if (charCount >= value.Length)
        {
            return value;
        }

        if (charCount < 0)
        {
            throw new ArgumentException("Character count cannot be negative.", nameof(charCount));
        }

        if (charCount == 0)
        {
            return string.Empty;
        }

        return value.Substring(0, charCount);
    }

    /// <summary>
    /// Returns the rightmost characters from a string.
    /// </summary>
    /// <param name="value">The string.</param>
    /// <param name="charCount">The number of characters to return.</param>
    /// <returns>The rightmost characters.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="charCount"/> is negative.</exception>
    public static string Right(this string value, int charCount)
    {
        if (charCount >= value.Length)
        {
            return value;
        }

        if (charCount < 0)
        {
            throw new ArgumentException("Character count cannot be negative.", nameof(charCount));
        }

        if (charCount == 0)
        {
            return string.Empty;
        }

        return value.Substring(value.Length - charCount, charCount);
    }

    /// <summary>
    /// Determines whether the string is null or empty.
    /// </summary>
    /// <param name="value">The string to check.</param>
    /// <returns>true if the string is null or empty; otherwise, false.</returns>
    public static bool IsNullOrEmpty(this string value) => string.IsNullOrEmpty(value);

    /// <summary>
    /// Determines whether the string has a value (is not null or empty).
    /// </summary>
    /// <param name="value">The string to check.</param>
    /// <returns>true if the string has a value; otherwise, false.</returns>
    public static bool HasValue(this string value) => !string.IsNullOrEmpty(value);

    /// <summary>
    /// Reverses the characters in a string.
    /// </summary>
    /// <param name="value">The string to reverse.</param>
    /// <returns>The reversed string.</returns>
    public static string Reverse(this string value)
    {
        var arr = value.ToArray();
        Array.Reverse(arr);
        return new string(arr);
    }

    /// <summary>
    /// Determines whether the string is a valid GUID format.
    /// </summary>
    /// <param name="value">The string to check.</param>
    /// <returns>true if the string is a valid GUID; otherwise, false.</returns>
    public static bool IsGUID(this string value)
    {
        const string pattern = "^[0-9a-zA-Z]{8}-[0-9a-zA-Z]{4}-[0-9a-zA-Z]{4}-[0-9a-zA-Z]{4}-[0-9a-zA-Z]{12}$";
        var match = Regex.Match(value, pattern, RegexOptions.None, RegexDefaults.MatchTimeout);
        return match.Success;
    }

    /// <summary>
    /// Converts a string to a GUID. If it cannot be converted to a GUID, returns the default value.
    /// </summary>
    /// <param name="value">The string to convert.</param>
    /// <param name="defaultValue">The default GUID to return if conversion fails.</param>
    /// <returns>The GUID or the default value.</returns>
    public static Guid ToGUID(this string value, Guid defaultValue) =>
        value.IsGUID() ? new Guid(value) : defaultValue;

    /// <summary>
    /// Gets a string that is valid to be used as a string value in SQL by escaping single quotes.
    /// </summary>
    /// <param name="value">The string to make SQL-safe.</param>
    /// <returns>The SQL-safe string with single quotes escaped.</returns>
    public static string GetSQLSafeString(this string value) => value.Replace("'", "''");
}
