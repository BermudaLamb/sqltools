namespace SqlTools.SqlBreakdown.Interfaces.Core;

/// <summary>
/// Represents an object that can generate SQL expressions with parameters.
/// </summary>
public interface ISql
{
    /// <summary>
    /// Gets the dictionary of parameter names and their values.
    /// </summary>
    Dictionary<string, object> ParameterValues { get; }

    /// <summary>
    /// Gets the SQL expression.
    /// </summary>
    string SqlExpression { get; }

    /// <summary>
    /// Gets all debug information.
    /// </summary>
    /// <returns>A string containing debug information.</returns>
    string GetAllDebugInfo();

    /// <summary>
    /// Prints all debug information to the debug output.
    /// </summary>
    void PrintAllDebugInfo();
}

/// <summary>
/// Represents a SQL object that supports appending additional SQL text.
/// </summary>
public interface ISqlAppendable : ISql
{
    /// <summary>
    /// Appends a string to the SQL expression.
    /// </summary>
    /// <param name="value">The string to append.</param>
    void Append(string value);
}

