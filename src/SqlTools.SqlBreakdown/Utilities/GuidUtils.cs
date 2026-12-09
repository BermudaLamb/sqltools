using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Provides utility methods for working with GUIDs including encoding, decoding, validation, and parsing operations.
/// </summary>
public static class GuidUtils
{
    #region Constants

    private const string GUID_STRING = @"(\{){0,1}[0-9a-fA-F]{8}\-[0-9a-fA-F]{4}\-[0-9a-fA-F]{4}\-[0-9a-fA-F]{4}\-[0-9a-fA-F]{12}(\}){0,1}";

    #endregion

    #region Encoding / Decoding

    /// <summary>
    /// Removes hyphens from the GUID and prefixes it with a "g".
    /// </summary>
    /// <param name="guid">The GUID to translate.</param>
    /// <returns>A string representation of the GUID with hyphens removed and prefixed with "g".</returns>
    public static string TranslateGuid(Guid guid)
    {
        string newguid = guid.ToString();
        newguid = newguid.Replace("-", string.Empty);
        return "g" + newguid;
    }

    /// <summary>
    /// Reconstructs a GUID from a string created by <see cref="TranslateGuid"/>.
    /// </summary>
    /// <param name="value">The translated GUID string.</param>
    /// <returns>The reconstructed GUID, or <see cref="Guid.Empty"/> if the input is invalid.</returns>
    public static Guid UnTranslateGuid(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return Guid.Empty;
        }

        if (value.Contains('-'))
        {
            // This function was called on an already valid guid
            return new Guid(value);
        }

        if (!value.StartsWith("g", StringComparison.OrdinalIgnoreCase))
        {
            return Guid.Empty;
        }

        if (value.Length != 33)
        {
            return Guid.Empty;
        }

        string newguid = value.Substring(1); // Get rid of trailing g

        newguid = newguid.Insert(8, "-");
        newguid = newguid.Insert(13, "-");
        newguid = newguid.Insert(18, "-");
        newguid = newguid.Insert(23, "-");

        return GetGuid(newguid);
    }

    /// <summary>
    /// Takes any string and converts it into a GUID by truncating to 32 characters and translating the character codes of invalid characters.
    /// Results are consistent for any given string, but are not guaranteed to be unique compared to results for other inputs.
    /// </summary>
    /// <param name="text">The text to convert to a GUID.</param>
    /// <returns>A GUID representation of the input text.</returns>
#pragma warning disable S3776 // Cognitive Complexity of methods should not be too high - GUID translation logic inherently complex
    public static Guid TranslateTextToGuid(string text)
#pragma warning restore S3776
    {
        string newguid = text.ToUpperInvariant();

        if (string.IsNullOrEmpty(newguid))
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
            return Guid.Empty;
        }

        // Make sure the string is the correct length
        var sb = new System.Text.StringBuilder(newguid);
        while (sb.Length < Guid.Empty.ToString().Length)
        {
            sb.Append(sb);
        }
        newguid = sb.ToString();

        if (newguid.Length > Guid.Empty.ToString().Length - 4)
        {
            newguid = newguid.Substring(newguid.Length - Guid.Empty.ToString().Length + 4);
        }

        // Insert dashes
        newguid = newguid.Insert(8, "-");
        newguid = newguid.Insert(13, "-");
        newguid = newguid.Insert(18, "-");
        newguid = newguid.Insert(23, "-");

        // Convert invalid characters
        const string valid = "0123456789ABCDEF";
        char[] guidChars = newguid.ToCharArray();

        for (int i = 0; i < guidChars.Length; i++)
        {
            char chr = guidChars[i];
            if (!valid.Contains(chr) && !((chr == '-') && (i == 8 || i == 13 || i == 18 || i == 23)))
            {
                guidChars[i] = valid[Math.Abs(StringUtils.GetHashCode32Bit(chr)) % valid.Length];
            }
        }

        newguid = new string(guidChars);

        // Here goes nothing
        try
        {
            return new Guid(newguid);
        }
        catch
        {
            if (Debugger.IsAttached)
            {
                Debugger.Break();
            }
            throw;
        }
    }

    /// <summary>
    /// Converts hyphens in the GUID to underscores, and prefixes it with a "G". This result is safe to use in a SQL expression.
    /// </summary>
    /// <param name="guid">The GUID to convert.</param>
    /// <returns>A SQL-safe column name representation of the GUID.</returns>
    public static string GetSqlColumnSafeGuid(Guid guid)
    {
        if (!_guidToColumnCache.TryGetValue(guid, out string? answer))
        {
            answer = "G" + guid.ToString().ToUpperInvariant().Replace("-", "_");
            _guidToColumnCache.TryAdd(guid, answer);
        }

        return answer;
    }

    private static readonly ConcurrentDictionary<Guid, string> _guidToColumnCache = new ConcurrentDictionary<Guid, string>();

    /// <summary>
    /// Reconstructs a GUID from a SQL-safe column name created by <see cref="GetSqlColumnSafeGuid"/>.
    /// </summary>
    /// <param name="columnName">The SQL-safe column name.</param>
    /// <returns>The reconstructed GUID.</returns>
    public static Guid GetGuidFromSqlColumnSafeGuid(string columnName)
    {
        string guidStr = columnName.Substring(1); // Remove G
        guidStr = guidStr.Replace("_", "-");
        return GetGuid(guidStr);
    }

    #endregion

    #region Validation

    /// <summary>
    /// Tests if the given string is a GUID.
    /// </summary>
    /// <param name="value">The string to test.</param>
    /// <returns><c>true</c> if the string is a valid GUID; otherwise, <c>false</c>.</returns>
    public static bool IsGuid(string value)
    {
        try
        {
            return Guid.TryParse(value, out _);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Tests if the given object is a GUID, or another type that can be cast to a GUID.
    /// </summary>
    /// <param name="value">The object to test.</param>
    /// <returns><c>true</c> if the object is or can be converted to a valid GUID; otherwise, <c>false</c>.</returns>
    public static bool IsGuid(object value)
    {
        if (value is Guid)
        {
            return true;
        }

        if (value is string strValue)
        {
            return IsGuid(strValue);
        }

        return IsGuid(value?.ToString()!);
    }

    /// <summary>
    /// Finds the first GUID in the given string using regex pattern matching.
    /// </summary>
    /// <param name="value">The string to search.</param>
    /// <returns>The first GUID found, or <see cref="Guid.Empty"/> if no GUID is found.</returns>
    public static Guid FindFirstGuid(string value)
    {
        Match match = FindFirstGuidRegex.Match(value);
        if (match.Success)
        {
            return new Guid(match.Value);
        }

        return Guid.Empty;
    }

    private static readonly Regex FindFirstGuidRegex = new Regex(
        "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexDefaults.MatchTimeout);

    #endregion

    #region Parsing

    /// <summary>
    /// Returns a new GUID from the specified string value.
    /// </summary>
    /// <param name="value">GUID as a string.</param>
    /// <param name="defaultValue">Default value to return if the GUID fails to parse.</param>
    /// <returns>A GUID parsed from the string, or the default value if parsing fails.</returns>
    public static Guid GetGuid(string value, Guid defaultValue)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return defaultValue;
            }

            if (Guid.TryParse(value, out Guid result))
            {
                return result;
            }

            return defaultValue;
        }
        catch
        {
            return defaultValue;
        }
    }

    /// <summary>
    /// Returns a new GUID from the specified string value, or <see cref="Guid.Empty"/> if the string doesn't contain a GUID.
    /// </summary>
    /// <param name="value">GUID as a string.</param>
    /// <returns>A GUID parsed from the string, or <see cref="Guid.Empty"/> if parsing fails.</returns>
    public static Guid GetGuid(string value)
    {
        return GetGuid(value, Guid.Empty);
    }

    /// <summary>
    /// Returns a new GUID from the specified object value.
    /// </summary>
    /// <param name="value">GUID as an object.</param>
    /// <returns>A GUID parsed from the object, or <see cref="Guid.Empty"/> if the object is null or parsing fails.</returns>
    public static Guid GetGuid(object value)
    {
        if (value == null)
        {
            return Guid.Empty;
        }

        return GetGuid(value.ToString()!, Guid.Empty);
    }

    /// <summary>
    /// Returns all GUIDs that are present in the input string.
    /// </summary>
    /// <param name="value">Any string with GUIDs.</param>
    /// <returns>A list of GUID strings found in the input.</returns>
    public static List<string> GetGuids(string value)
    {
        MatchCollection matches = Regex.Matches(value, GUID_STRING, RegexOptions.None, RegexDefaults.MatchTimeout);
        return matches.Cast<Match>().Select(x => x.Value).ToList();
    }

    #endregion
}

