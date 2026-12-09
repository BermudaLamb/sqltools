using System.Text;
using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Classes;

/// <summary>
/// Represents a SQL filter with an expression and parameters.
/// Implements SQL appendable and SQL interfaces for query building.
/// </summary>
public class SqlFilter : ISqlAppendable
{
    private readonly StringBuilder _sqlExpression;
    private readonly Dictionary<string, object> _parameterValues;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlFilter"/> class.
    /// </summary>
    public SqlFilter()
    {
        _sqlExpression = new StringBuilder();
        _parameterValues = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlFilter"/> class with an expression and parameters.
    /// </summary>
    /// <param name="expression">The SQL filter expression.</param>
    /// <param name="parameterNameValue">Parameter name-value pairs (must be even number of elements).</param>
    public SqlFilter(string expression, params object[] parameterNameValue)
    {
        _sqlExpression = new StringBuilder(expression);
        _parameterValues = [];

        if (parameterNameValue.Length % 2 != 0)
        {
            throw new InvalidOperationException("The paramarray should have even #s");
        }

        for (int i = 0; i < parameterNameValue.Length; i += 2)
        {
            _parameterValues.Add(parameterNameValue[i].ToString()!, parameterNameValue[i + 1]);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlFilter"/> class by copying another filter.
    /// </summary>
    /// <param name="filter">The filter to copy.</param>
    public SqlFilter(SqlFilter filter)
    {
        _sqlExpression = new StringBuilder(filter.SqlExpression);
        _parameterValues = [];

        foreach (var key in filter.ParameterValues.Keys)
        {
            _parameterValues.Add(key, filter.ParameterValues[key]);
        }
    }

    /// <summary>
    /// Gets or sets the SQL expression.
    /// </summary>
    public string SqlExpression
    {
        get => _sqlExpression.ToString();
        set => _sqlExpression.Clear().Append(value);
    }

    /// <summary>
    /// Gets the parameter values dictionary.
    /// </summary>
    public Dictionary<string, object> ParameterValues => _parameterValues;

    /// <summary>
    /// Adds a parameter to the filter.
    /// </summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="value">The parameter value.</param>
    public void AddParameter(string name, object value)
    {
        _parameterValues.Add(name, value);
    }

    /// <summary>
    /// Combines this filter with another filter using AND logic.
    /// </summary>
    /// <param name="filter">The filter to AND with this one.</param>
    /// <exception cref="InvalidOperationException">Thrown when parameters conflict.</exception>
    public void AndAnotherFilter(ISql filter)
    {
        if (string.IsNullOrEmpty(SqlExpression))
        {
            SqlExpression = filter.SqlExpression;
        }
        else
        {
            SqlExpression = $"({SqlExpression}) AND ({filter.SqlExpression})";
        }

        foreach (var kvPair in filter.ParameterValues)
        {
            if (!ParameterValues.TryGetValue(kvPair.Key, out object? existing))
            {
                // Add if new param
                ParameterValues.Add(kvPair.Key, kvPair.Value);
            }
            else
            {
                if (!existing.Equals(kvPair.Value))
                {
                    throw new InvalidOperationException("Combining two filters that use the same parameter but have different values is illegal.");
                }
            }
        }
    }

    /// <summary>
    /// Appends a string to the SQL expression.
    /// </summary>
    /// <param name="value">The string to append.</param>
    public void Append(string value)
    {
        _sqlExpression.Append(value);
    }

    /// <summary>
    /// Gets all debug information including the SQL and parameters.
    /// </summary>
    /// <returns>A debug information string.</returns>
    public string GetAllDebugInfo()
    {
        var sb = new System.Text.StringBuilder();

        // Add parameter declarations
        foreach (var param in ParameterValues)
        {
            sb.AppendLine($"DECLARE {param.Key} nvarchar(max)");
            if (param.Value == null)
            {
                sb.AppendLine($"SET {param.Key} = null");
            }
            else
            {
                sb.AppendLine($"SET {param.Key} = '{param.Value}'");
            }
        }

        sb.AppendLine();
        sb.Append(SqlExpression);

        return sb.ToString();
    }

    /// <summary>
    /// Prints all debug information to the debug output.
    /// </summary>
    public void PrintAllDebugInfo()
    {
        System.Diagnostics.Debug.Print(GetAllDebugInfo());
    }
}

