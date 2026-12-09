namespace SqlTools.SqlServer.Exceptions;

/// <summary>
/// Exception thrown when Common Table Expression (CTE) validation fails.
/// Provides context about what CTE validation rule was violated.
/// </summary>
public class CteValidationException : Exception
{
    /// <summary>
    /// Gets the name of the CTE that failed validation.
    /// </summary>
    public string? CteName { get; }

    /// <summary>
    /// Gets the validation rule that was violated.
    /// </summary>
    public string ValidationRule { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CteValidationException"/> class.
    /// </summary>
    /// <param name="message">The error message describing the validation failure.</param>
    /// <param name="cteName">The name of the CTE that failed validation (optional).</param>
    /// <param name="validationRule">The validation rule that was violated.</param>
    /// <example>
    /// <code>
    /// throw new CteValidationException(
    ///     "CTE table name cannot be empty",
    ///     null,
    ///     "TableNameRequired"
    /// );
    /// </code>
    /// </example>
    public CteValidationException(string message, string? cteName, string validationRule)
        : base(FormatMessage(message, cteName, validationRule))
    {
        CteName = cteName;
        ValidationRule = validationRule ?? "UnknownRule";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CteValidationException"/> class with an inner exception.
    /// </summary>
    /// <param name="message">The error message describing the validation failure.</param>
    /// <param name="cteName">The name of the CTE that failed validation (optional).</param>
    /// <param name="validationRule">The validation rule that was violated.</param>
    /// <param name="innerException">The exception that caused this validation failure.</param>
    public CteValidationException(string message, string? cteName, string validationRule, Exception innerException)
        : base(FormatMessage(message, cteName, validationRule), innerException)
    {
        CteName = cteName;
        ValidationRule = validationRule ?? "UnknownRule";
    }

    private static string FormatMessage(string message, string? cteName, string validationRule)
    {
        var formatted = message;

        if (!string.IsNullOrEmpty(cteName))
        {
            formatted = $"{message} (CTE: '{cteName}')";
        }

        formatted += $"\nValidation Rule: {validationRule}";

        // Add helpful hints based on common validation rules
        formatted += GetValidationHint(validationRule);

        return formatted;
    }

    private static string GetValidationHint(string validationRule)
    {
        return validationRule switch
        {
            "TableNameRequired" => "\nHint: Every CTE must have a non-empty table name.",
            "QueryRequired" => "\nHint: CTE must have either a Query or Sql property set.",
            "DuplicateCteName" => "\nHint: Each CTE name must be unique within a query.",
            "CircularReference" => "\nHint: CTEs cannot reference themselves (except in recursive CTEs).",
            "ColumnCountMismatch" => "\nHint: CTE column list count must match SELECT column count.",
            "RecursiveWithoutFlag" => "\nHint: Set IsRecursive = true for recursive CTEs.",
            _ => string.Empty
        };
    }
}
