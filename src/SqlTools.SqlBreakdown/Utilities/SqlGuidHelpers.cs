using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL GUID handling helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Prepares a GUID string for SQL IN clauses by adding quotes and commas.
    /// </summary>
    /// <param name="guidString">The comma-separated GUID string.</param>
    /// <returns>A SQL-ready GUID string with quotes.</returns>
    public static string PrepareGuidStringForSql(string guidString)
    {
        if (string.IsNullOrEmpty(guidString))
        {
            return string.Empty;
        }

        string newGuidString = guidString.TrimEnd(',');

        if (!newGuidString.StartsWith('\''))
        {
            newGuidString = "'" + newGuidString;
            newGuidString = newGuidString.Replace(",", "','");
            newGuidString = newGuidString + "'";
        }

        return newGuidString;
    }

    /// <summary>
    /// Prepares a list of GUIDs for SQL IN clauses.
    /// </summary>
    /// <param name="guidList">The list of GUIDs.</param>
    /// <returns>A SQL-ready GUID string with quotes and commas.</returns>
    public static string PrepareGuidStringForSql(List<Guid> guidList)
    {
        var sb = new StringBuilder();

        foreach (Guid g in guidList)
        {
            sb.Append('\'');
            sb.Append(g.ToString());
            sb.Append('\'');
            sb.Append(',');
        }

        return sb.ToString().Trim().TrimEnd(',');
    }
}

