using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL column and alias helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// A parameter name, without its prefix, for a column: the name without the brackets or quotes
    /// around it, and with any other character that can't be in a parameter name as <c>_</c>.
    /// So <c>[Name]</c> gives <c>Name</c>, and <c>[Order Date]</c> gives <c>Order_Date</c> (#142).
    /// </summary>
    /// <param name="columnName">The column name, bracketed or quoted or not.</param>
    /// <returns>The parameter name, for an <c>@</c> or <c>:</c> to go in front of.</returns>
    public static string GetParameterName(string columnName)
    {
        ArgumentNullException.ThrowIfNull(columnName);

        string name = columnName.Trim();
        if (name.Length >= 2 && ((name[0] == '[' && name[^1] == ']') || (name[0] == '"' && name[^1] == '"')))
        {
            name = name[1..^1];
        }

        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        return sb.ToString();
    }

    /// <summary>
    /// Converts a list of column names to a SQL-safe bracketed column list.
    /// </summary>
    /// <param name="columnNames">The list of column names.</param>
    /// <returns>A comma-separated string of bracketed column names.</returns>
    public static string GetSqlSafeColumnList(List<string> columnNames)
    {
        var sb = new StringBuilder();

        for (int i = 0; i < columnNames.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            string trimmed = columnNames[i].Trim();
            if (trimmed.StartsWith('['))
            {
                sb.Append(columnNames[i]);
            }
            else
            {
                sb.Append($"[{columnNames[i]}]");
            }
        }

        return sb.ToString();
    }
}

