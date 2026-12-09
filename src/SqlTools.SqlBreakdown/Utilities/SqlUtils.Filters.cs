using System.Text;
using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// SQL utility methods for filter generation and SQL operations (Part 3 - Filters).
/// </summary>
public static partial class SqlUtils
{
    /// <summary>
    /// Creates a SQL filter based on a column name, operation, and value.
    /// </summary>
    /// <param name="columnName">The column name to filter on.</param>
    /// <param name="operation">The filter operation to perform.</param>
    /// <param name="value">The value to filter by.</param>
    /// <returns>An ISQL filter object with the generated SQL and parameters.</returns>
    public static ISql GetFilterSql(string columnName, FilterOperation operation, string value)
    {
        var filter = new SqlFilter();
        string param = "@" + GuidUtils.TranslateGuid(Guid.NewGuid());

        // Try to convert string to double (will only be used for some operators); on failure dblValue stays at 0.0 by design.
        _ = double.TryParse(value, out double dblValue);

        // Optimize IN if only one value
        if (operation == FilterOperation.In && !value.Contains(','))
        {
            operation = FilterOperation.Equal;
        }

        switch (operation)
        {
            case FilterOperation.Contains:
                filter.SqlExpression = $"{columnName} like {param}";
                filter.ParameterValues.Add(param, $"%{value}%");
                break;

            case FilterOperation.EndsWith:
                filter.SqlExpression = $"{columnName} like {param}";
                filter.ParameterValues.Add(param, $"%{value}");
                break;

            case FilterOperation.Equal:
            case FilterOperation.EqualNumeric:
                filter.SqlExpression = $"{columnName} = {param}";
                filter.ParameterValues.Add(param, value);
                break;

            case FilterOperation.GreaterThan:
                filter.SqlExpression = $"{columnName} > {param}";
                filter.ParameterValues.Add(param, dblValue);
                break;

            case FilterOperation.GreaterThanEqualTo:
                filter.SqlExpression = $"{columnName} >= {param}";
                filter.ParameterValues.Add(param, dblValue);
                break;

            case FilterOperation.In:
                filter.SqlExpression = $"{columnName} in (Select Val From dbo.ConvertCSValuesToTable({param}, ','))";
                filter.ParameterValues.Add(param, value);
                break;

            case FilterOperation.LessThan:
                filter.SqlExpression = $"{columnName} < {param}";
                filter.ParameterValues.Add(param, dblValue);
                break;

            case FilterOperation.LessThanEqualTo:
                filter.SqlExpression = $"{columnName} <= {param}";
                filter.ParameterValues.Add(param, dblValue);
                break;

            case FilterOperation.NotEqual:
            case FilterOperation.NotEqualNumeric:
                filter.SqlExpression = $"{columnName} <> {param}";
                filter.ParameterValues.Add(param, value);
                break;

            case FilterOperation.NotIn:
            case FilterOperation.Exclude:
                filter.SqlExpression = $"{columnName} not in (Select Val From dbo.ConvertCSValuesToTable({param}, ','))";
                filter.ParameterValues.Add(param, value);
                break;

            case FilterOperation.StartsWith:
                filter.SqlExpression = $"{columnName} like {param}";
                filter.ParameterValues.Add(param, $"{value}%");
                break;

            case FilterOperation.DoesNotStartWith:
                filter.SqlExpression = $"{columnName} not like {param}";
                filter.ParameterValues.Add(param, $"{value}%");
                break;

            case FilterOperation.NotContains:
                filter.SqlExpression = $"{columnName} not like {param}";
                filter.ParameterValues.Add(param, $"%{value}%");
                break;

            case FilterOperation.Between:
                // Special handling for between
                // Assumes value is a comma separated string of 2 values
                string param2 = "@" + GuidUtils.TranslateGuid(Guid.NewGuid());
                List<string> values = ArrayUtils.GetGenericListFromCsv(value);

                if (values.Count == 2)
                {
                    string value1 = values[0];
                    string value2 = values[1];

                    filter.SqlExpression = $"{columnName} between {param} and {param2}";
                    filter.ParameterValues.Add(param, value1);
                    filter.ParameterValues.Add(param2, value2);
                }
                else
                {
                    // If values is not valid, we will make sure no result is returned
                    filter.SqlExpression = "0 = 1";
                }
                break;

            case FilterOperation.BetweenDateFilter:
                // Special handling for date filters
                List<string> dateValues = ArrayUtils.GetGenericListFromCsv(value);
                // We want to make sure to wrap everything within brackets so that we don't counterfeit other clauses
                var sb = new StringBuilder("(");

                for (int i = 0; i < dateValues.Count - 1; i += 2)
                {
                    string value1 = dateValues[i];
                    string value2 = dateValues[i + 1];

                    string parameter1 = "@" + GuidUtils.TranslateGuid(Guid.NewGuid());
                    string parameter2 = "@" + GuidUtils.TranslateGuid(Guid.NewGuid());

                    sb.Append($"({columnName} = {parameter1} and FISCAL_YEAR.[FiscalYearID] = {parameter2}) or ");
                    filter.ParameterValues.Add(parameter1, value1);
                    filter.ParameterValues.Add(parameter2, value2);
                }

                int lastCloseParen = sb.ToString().LastIndexOf(')');
                filter.SqlExpression = string.Concat(sb.ToString().AsSpan(0, lastCloseParen + 1), ")");
                break;

            case FilterOperation.NotBetween:
                // Special handling for not between
                // Assumes value is a comma separated string of 2 values
                string notParam2 = "@" + GuidUtils.TranslateGuid(Guid.NewGuid());
                List<string> notBetweenValues = ArrayUtils.GetGenericListFromCsv(value);

                if (notBetweenValues.Count == 2)
                {
                    string value1 = notBetweenValues[0];
                    string value2 = notBetweenValues[1];

                    filter.SqlExpression = $"{columnName} not between {param} and {notParam2}";
                    filter.ParameterValues.Add(param, value1);
                    filter.ParameterValues.Add(notParam2, value2);
                }
                else
                {
                    // If values is not valid, we will make sure no result is returned
                    filter.SqlExpression = "0 = 1";
                }
                break;

            case FilterOperation.BetweenDates:
                List<string> betweenDateValues = ArrayUtils.GetGenericListFromCsv(value);

                if (betweenDateValues.Count == 2)
                {
                    DateTime value1 = Convert.ToDateTime(betweenDateValues[0]);
                    DateTime value2 = Convert.ToDateTime(betweenDateValues[1]);
                    filter.SqlExpression = GetFilterValueForBetweenDates(value1, value2);
                }
                else
                {
                    // If values is not valid, we will make sure no result is returned
                    filter.SqlExpression = "0 = 1";
                }
                break;

            default:
                throw new NotImplementedEnumValueException<FilterOperation>(operation);
        }

        return filter;
    }

    /// <summary>
    /// Updates dimension member permission sets based on provided criteria.
    /// NOTE: This method requires SimpleSQLRunner which has not been converted.
    /// </summary>
    /// <param name="permissionId">The permission set ID.</param>
    /// <param name="dimLootIdCol">The dimension loot ID column name.</param>
    /// <param name="framework">The framework name.</param>
    /// <param name="dimSqlObj">The dimension SQL object name.</param>
    /// <param name="prefix">The prefix for the loot ID.</param>
    /// <remarks>
    /// <para>Original implementation (requires SimpleSQLRunner):</para>
    /// <code>
    /// string sql;
    /// if (!string.IsNullOrEmpty(prefix))
    /// {
    ///     sql = $"update S3Loot set PermissionSetID = {permissionId} where LootID in(select '{prefix}&pipe;'+cast(d.{dimLootIdCol} as nvarchar) from [{framework}].[{dimSqlObj}] d)";
    /// }
    /// else
    /// {
    ///     sql = $"update S3Loot set PermissionSetID = {permissionId} where LootID in(select cast(d.{dimLootIdCol} as nvarchar) from [{framework}].[{dimSqlObj}] d)";
    /// }
    ///
    /// var cmd = new SimpleSQLRunner.SimpleSQLCommand(sql);
    ///
    /// try
    /// {
    ///     SimpleSQLRunner.ExecuteDatatable(cmd);
    /// }
    /// catch (Exception ex)
    /// {
    ///     ErrorLogFactory.LogHandled(ex);
    ///     // Ignore error and return empty list
    /// }
    /// </code>
    /// </remarks>
    /// <exception cref="NotImplementedException">This method requires SimpleSQLRunner which has not been converted.</exception>
    public static void UpdateDimMemPermSet(int permissionId, string dimLootIdCol, string framework, string dimSqlObj, string prefix)
    {
        throw new NotImplementedException("This method requires SimpleSQLRunner which has not been converted.");
    }

    /// <summary>
    /// Checks if the specified object is backed by a view in the database.
    /// NOTE: This method requires SimpleSQLRunner which has not been converted.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="objectName">The object name.</param>
    /// <returns><c>true</c> if the object is a view; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// <para>Original implementation (requires SimpleSQLRunner):</para>
    /// <code>
    /// var cmd = new SimpleSQLRunner.SimpleSQLCommand("select [dbo].[IsView](@schema,@object)");
    /// cmd.AddParameter("@schema", schemaName);
    /// cmd.AddParameter("@object", objectName);
    /// return (bool)SimpleSQLRunner.ExecuteScalar(cmd);
    /// </code>
    /// </remarks>
    /// <exception cref="NotImplementedException">This method requires SimpleSQLRunner which has not been converted.</exception>
    public static bool IsViewBacked(string schemaName, string objectName)
    {
        throw new NotImplementedException("This method requires SimpleSQLRunner which has not been converted.");
    }

    /// <summary>
    /// Checks if the specified object is backed by a table in the database.
    /// NOTE: This method requires SimpleSQLRunner which has not been converted.
    /// </summary>
    /// <param name="schemaName">The schema name.</param>
    /// <param name="tableName">The table name.</param>
    /// <returns><c>true</c> if the object is a table; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// <para>Original implementation (requires SimpleSQLRunner):</para>
    /// <code>
    /// var cmd = new SimpleSQLRunner.SimpleSQLCommand("select [dbo].[TableExists](@SchemaName,@TableName)");
    /// cmd.AddParameter("@SchemaName", schemaName);
    /// cmd.AddParameter("@TableName", tableName);
    /// return (bool)SimpleSQLRunner.ExecuteScalar(cmd);
    /// </code>
    /// </remarks>
    /// <exception cref="NotImplementedException">This method requires SimpleSQLRunner which has not been converted.</exception>
    public static bool IsTableBacked(string schemaName, string tableName)
    {
        throw new NotImplementedException("This method requires SimpleSQLRunner which has not been converted.");
    }
}

