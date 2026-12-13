namespace SqlTools.SqlBreakdown.Exceptions;

/// <summary>
/// Exception thrown when an enum value is not implemented or handled.
/// </summary>
/// <typeparam name="T">The enum type.</typeparam>
public class NotImplementedEnumValueException<T> : Exception
{
    private const string MESSAGE_TEMPLATE = "{0} of type {1} is not implemented.";

    /// <summary>
    /// Initializes a new instance of the <see cref="NotImplementedEnumValueException{T}"/> class.
    /// </summary>
    public NotImplementedEnumValueException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NotImplementedEnumValueException{T}"/> class with a specific enum value.
    /// </summary>
    /// <param name="aValue">The unimplemented enum value.</param>
    public NotImplementedEnumValueException(T aValue)
        : base(string.Format(MESSAGE_TEMPLATE, aValue?.ToString(), aValue?.GetType().ToString()))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NotImplementedEnumValueException{T}"/> class with a specific enum value and inner exception.
    /// </summary>
    /// <param name="aValue">The unimplemented enum value.</param>
    /// <param name="innerException">The inner exception.</param>
    public NotImplementedEnumValueException(T aValue, Exception innerException)
        : base(string.Format(MESSAGE_TEMPLATE, aValue?.ToString(), aValue?.GetType().ToString()), innerException)
    {
    }
}

