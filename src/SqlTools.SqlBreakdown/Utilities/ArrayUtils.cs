using System.Collections;
using System.Diagnostics;
using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Provides utility methods for working with arrays, lists, and CSV conversions.
/// </summary>
public static class ArrayUtils
{
    private static readonly char ENCODED_LIST_DELIMITER = ',';
    private static readonly char ILLEGAL_CHARACTER = (char)8;

    /// <summary>
    /// Specifies the type of quotes to use when converting lists to strings.
    /// </summary>
    public enum QuoteType
    {
        /// <summary>
        /// No quotes.
        /// </summary>
        None,

        /// <summary>
        /// Single quotes.
        /// </summary>
        Single,

        /// <summary>
        /// Double quotes.
        /// </summary>
        Double
    }

    /// <summary>
    /// Returns an array of the specified type.
    /// </summary>
    /// <typeparam name="T">The type of array elements.</typeparam>
    /// <param name="values">The values to include in the array.</param>
    /// <returns>An array containing the specified values.</returns>
    public static T[] NewArray<T>(params T[] values)
    {
        return values;
    }

    /// <summary>
    /// Converts a comma-separated value string to a GUID array.
    /// </summary>
    /// <param name="csv">The comma-separated GUID values.</param>
    /// <returns>An array of GUIDs parsed from the CSV string.</returns>
    public static Guid[] GetGuidArrayFromCsv(string csv)
    {
        string[] sArray = csv.Split(',');
        var gList = new List<Guid>();

        foreach (string s in sArray)
        {
            gList.Add(GuidUtils.GetGuid(s));
        }

        return gList.ToArray();
    }

    /// <summary>
    /// Converts a comma-separated value string to an ArrayList.
    /// </summary>
    /// <param name="csv">The comma-separated values.</param>
    /// <returns>An ArrayList containing the parsed values.</returns>
    public static ArrayList GetArrayListFromCsv(string csv)
    {
        try
        {
            var list = new ArrayList();
            string temp = csv;

            while (temp.Length > 0)
            {
                string item;
                int commaIndex = temp.IndexOf(',');

                if (commaIndex > 0)
                {
                    item = temp.Substring(0, commaIndex);
                    temp = temp.Substring(commaIndex + 1).TrimStart();
                }
                else
                {
                    item = temp;
                    temp = string.Empty;
                }

                list.Add(item);
            }

            return list;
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
    /// Converts a comma-separated value string to a generic list of GUIDs.
    /// </summary>
    /// <param name="csv">The comma-separated GUID values.</param>
    /// <returns>A list of GUIDs parsed from the CSV string.</returns>
    public static List<Guid> GetGuidListFromCsv(string csv)
    {
        if (string.IsNullOrEmpty(csv))
        {
            return [];
        }

        try
        {
            string[] array = csv.Split(',');
            var list = new List<Guid>();

            foreach (string s in array)
            {
                string tmp = s.Trim();
                if (Guid.TryParse(tmp, out Guid tempGuid))
                {
                    list.Add(tempGuid);
                }
            }

            return list;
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
    /// Converts a comma-separated value string to a generic list of strings.
    /// </summary>
    /// <param name="csv">The comma-separated values.</param>
    /// <returns>A list of strings parsed from the CSV string.</returns>
    public static List<string> GetGenericListFromCsv(string csv)
    {
        var list = new List<string>();

        if (!string.IsNullOrEmpty(csv))
        {
            list.AddRange(csv.Split(',').Select(obj => obj.Trim()));
        }

        return list;
    }

    /// <summary>
    /// Converts a comma-separated value string to a generic list of integers.
    /// </summary>
    /// <param name="csv">The comma-separated integer values.</param>
    /// <returns>A list of integers parsed from the CSV string.</returns>
    public static List<int> GetIntegerListFromCsv(string csv)
    {
        var list = new List<int>();

        foreach (string strInt in csv.Split(','))
        {
            if (int.TryParse(strInt, out int tempInt))
            {
                list.Add(tempInt);
            }
        }

        return list;
    }

    /// <summary>
    /// Converts an ArrayList to a comma-separated value string.
    /// </summary>
    /// <param name="list">The ArrayList to convert.</param>
    /// <returns>A comma-separated string representation of the list.</returns>
    public static string GetCsvFromArrayList(ArrayList list)
    {
        var sb = new StringBuilder();
        bool isFirst = true;

        for (int i = 0; i < list.Count; i++)
        {
            if (!isFirst)
            {
                sb.Append(',');
            }
            sb.Append(list[i]?.ToString());
            isFirst = false;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Converts a generic list of strings to a comma-separated value string.
    /// </summary>
    /// <param name="list">The list to convert.</param>
    /// <returns>A comma-separated string representation of the list.</returns>
    public static string GetCsvFromGenericList(List<string> list)
    {
        return string.Join(",", list);
    }

    /// <summary>
    /// Converts a generic list of strings to a comma-separated value string with optional quotes.
    /// </summary>
    /// <param name="list">The list to convert.</param>
    /// <param name="quoteType">The type of quotes to use around each value.</param>
    /// <returns>A comma-separated string representation of the list with quotes.</returns>
    public static string GetCsvFromGenericList(List<string> list, QuoteType quoteType)
    {
        if (quoteType == QuoteType.None)
        {
            return GetCsvFromGenericList(list);
        }

        var sb = new StringBuilder();
        bool isFirst = true;

        foreach (string istring in list)
        {
            if (!isFirst)
            {
                sb.Append(',');
            }

            switch (quoteType)
            {
                case QuoteType.Double:
                    sb.Append('"');
                    sb.Append(istring);
                    sb.Append('"');
                    break;
                case QuoteType.Single:
                    sb.Append('\'');
                    sb.Append(istring);
                    sb.Append('\'');
                    break;
                default:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break();
                    }
                    sb.Append(istring);
                    break;
            }

            isFirst = false;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Converts a generic list of GUIDs to a comma-separated value string with optional quotes.
    /// </summary>
    /// <param name="list">The list of GUIDs to convert.</param>
    /// <param name="quoteType">The type of quotes to use around each GUID.</param>
    /// <returns>A comma-separated string representation of the GUID list.</returns>
    public static string GetCsvFromGenericListOfGuids(IList<Guid> list, QuoteType quoteType = QuoteType.None)
    {
        if (list == null)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        bool isFirst = true;

        foreach (Guid g in list)
        {
            if (!isFirst)
            {
                sb.Append(',');
            }

            switch (quoteType)
            {
                case QuoteType.None:
                    sb.Append(g.ToString());
                    break;
                case QuoteType.Double:
                    sb.Append('"');
                    sb.Append(g.ToString());
                    sb.Append('"');
                    break;
                case QuoteType.Single:
                    sb.Append('\'');
                    sb.Append(g.ToString());
                    sb.Append('\'');
                    break;
                default:
                    if (Debugger.IsAttached)
                    {
                        Debugger.Break();
                    }
                    sb.Append(g.ToString());
                    break;
            }

            isFirst = false;
        }

        return sb.ToString();
    }

    /// <summary>
    /// Encodes a list of strings into a single string with special delimiter handling.
    /// </summary>
    /// <param name="list">The list of strings to encode.</param>
    /// <returns>An encoded string representation of the list.</returns>
    public static string Encode(List<string> list)
    {
        var result = new StringBuilder();

        for (int i = 0; i < list.Count - 1; i++)
        {
            result.Append(EncodeString(list[i]));
            result.Append(ENCODED_LIST_DELIMITER);
        }

        if (list.Count > 0)
        {
            result.Append(EncodeString(list[list.Count - 1]));
        }

        return result.ToString();
    }

    /// <summary>
    /// Encodes a single string by replacing delimiters with illegal characters.
    /// </summary>
    /// <param name="stringToEncode">The string to encode.</param>
    /// <returns>The encoded string.</returns>
    private static string EncodeString(string stringToEncode)
    {
        return stringToEncode.Replace(ENCODED_LIST_DELIMITER, ILLEGAL_CHARACTER);
    }

    /// <summary>
    /// Converts an enumerable collection of strings to a GUID array.
    /// </summary>
    /// <param name="strings">The collection of string representations of GUIDs.</param>
    /// <returns>An array of GUIDs.</returns>
    public static Guid[] ConvertToGuidArray(IEnumerable strings)
    {
        var guids = new List<Guid>();

        foreach (object obj in strings)
        {
            guids.Add(new Guid(obj.ToString()!));
        }

        return guids.ToArray();
    }

    /// <summary>
    /// Converts an enumerable collection of strings to a GUID list.
    /// </summary>
    /// <param name="strings">The collection of string representations of GUIDs.</param>
    /// <returns>A list of GUIDs.</returns>
    public static List<Guid> ConvertToGuidList(IEnumerable strings)
    {
        var guids = new List<Guid>();

        foreach (object obj in strings)
        {
            guids.Add(new Guid(obj.ToString()!));
        }

        return guids;
    }

    /// <summary>
    /// Converts a GUID list string to a generic list of GUIDs.
    /// </summary>
    /// <param name="guidListAsString">The comma-separated GUID string.</param>
    /// <returns>A list of GUIDs, or an empty list if the input is empty.</returns>
    public static List<Guid> ConvertGuidStringToList(string guidListAsString)
    {
        if (string.IsNullOrEmpty(guidListAsString))
        {
            return [];
        }

        var list = new List<Guid>();
        string[] guidStringArray = guidListAsString.Split(',');

        foreach (string guidString in guidStringArray)
        {
            list.Add(new Guid(guidString));
        }

        return list;
    }

    /// <summary>
    /// Converts a generic enumerable of GUIDs to a string representation.
    /// </summary>
    /// <param name="guidList">The list of GUIDs to convert.</param>
    /// <param name="surroundWithChar">Optional character to surround each GUID with.</param>
    /// <returns>A string representation of the GUID list.</returns>
    public static string ConvertGuidListToString(IEnumerable<Guid> guidList, string surroundWithChar = "")
    {
        if (guidList == null)
        {
            return string.Empty;
        }

        var guidString = new StringBuilder();
        bool isFirst = true;

        foreach (Guid guid in guidList)
        {
            if (!isFirst)
            {
                guidString.Append(',');
            }

            isFirst = false;
            guidString.Append(surroundWithChar);
            guidString.Append(guid.ToString());
            guidString.Append(surroundWithChar);
        }

        return guidString.ToString();
    }

    /// <summary>
    /// Converts a generic enumerable of GUIDs to a list of string representations.
    /// </summary>
    /// <param name="guidList">The list of GUIDs to convert.</param>
    /// <returns>A list of string representations of the GUIDs.</returns>
    public static List<string> ConvertGuidListToStringList(IEnumerable<Guid> guidList)
    {
        var retList = new List<string>();

        foreach (Guid guidObj in guidList)
        {
            retList.Add(guidObj.ToString());
        }

        return retList;
    }

    /// <summary>
    /// Returns the intersection of two GUID lists (GUIDs present in both lists).
    /// </summary>
    /// <param name="guidList1">The first GUID list.</param>
    /// <param name="guidList2">The second GUID list.</param>
    /// <returns>A list containing GUIDs that are present in both input lists.</returns>
    public static List<Guid> GetGuidListsIntersection(List<Guid> guidList1, List<Guid> guidList2)
    {
        var finalList = new List<Guid>();
        var foundGuids = new Dictionary<Guid, bool>();

        if (guidList1 != null)
        {
            foreach (Guid g in guidList1.Where(g => !foundGuids.ContainsKey(g)))
            {
                foundGuids.Add(g, true);
            }
        }

        if (guidList2 != null)
        {
            finalList.AddRange(guidList2.Where(g => foundGuids.ContainsKey(g)));
        }

        return finalList;
    }

    /// <summary>
    /// Returns the first non-null object from the provided parameters.
    /// </summary>
    /// <param name="values">The objects to evaluate.</param>
    /// <returns>The first non-null object, or null if all are null.</returns>
    public static object? Coalesce(params object[] values)
    {
        return values.FirstOrDefault(y => y != null);
    }
}

