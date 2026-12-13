using System.Text;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL column and alias helper methods.
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Appends a column expression with alias and comma to a StringBuilder.
    /// </summary>
    /// <param name="stringBuilder">The StringBuilder to append to.</param>
    /// <param name="alias">The table alias.</param>
    /// <param name="columnName">The column name.</param>
    public static void AppendAliasColumnWithComma(StringBuilder stringBuilder, string alias, string columnName)
    {
        stringBuilder.Append(alias);
        stringBuilder.Append('.');
        stringBuilder.Append(columnName);
        stringBuilder.AppendLine(",");
    }

    /// <summary>
    /// Gets a column expression with alias and comma.
    /// </summary>
    /// <param name="alias">The table alias.</param>
    /// <param name="columnName">The column name.</param>
    /// <returns>A formatted column expression string.</returns>
    public static string GetAliasColumnWithComma(string alias, string columnName)
    {
        var sb = new StringBuilder();
        AppendAliasColumnWithComma(sb, alias, columnName);
        return sb.ToString();
    }

    /// <summary>
    /// Appends a CAST expression with alias and comma to a StringBuilder.
    /// </summary>
    /// <param name="stringBuilder">The StringBuilder to append to.</param>
    /// <param name="alias">The table alias.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="dataType">The target data type for CAST.</param>
    public static void AppendAliasColumnWithCommaCasting(StringBuilder stringBuilder, string alias, string columnName, string dataType)
    {
        AppendAliasColumnWithCommaCasting(stringBuilder, alias, columnName, columnName, dataType);
    }

    /// <summary>
    /// Appends a CAST expression with alias, new column name, and comma to a StringBuilder.
    /// </summary>
    /// <param name="stringBuilder">The StringBuilder to append to.</param>
    /// <param name="alias">The table alias.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="newColumnName">The alias for the result column.</param>
    /// <param name="dataType">The target data type for CAST.</param>
    public static void AppendAliasColumnWithCommaCasting(StringBuilder stringBuilder, string alias, string columnName, string newColumnName, string dataType)
    {
        stringBuilder.Append("CAST(");
        stringBuilder.Append(alias);
        stringBuilder.Append('.');
        stringBuilder.Append(columnName);
        stringBuilder.Append(" AS ");
        stringBuilder.Append(dataType);
        stringBuilder.Append(") AS ");
        stringBuilder.Append(newColumnName);
        stringBuilder.AppendLine(",");
    }

    /// <summary>
    /// Gets a CAST expression with alias and comma.
    /// </summary>
    /// <param name="alias">The table alias.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="dataType">The target data type for CAST.</param>
    /// <returns>A formatted CAST expression string.</returns>
    public static string GetAliasColumnWithCommaCasting(string alias, string columnName, string dataType)
    {
        var sb = new StringBuilder();
        AppendAliasColumnWithCommaCasting(sb, alias, columnName, dataType);
        return sb.ToString();
    }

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

