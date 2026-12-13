namespace SqlTools.SqlBreakdown.Exceptions;

/// <summary>
/// Exception thrown when a catastrophic failure occurs that should not be recoverable.
/// </summary>
public class CatastrophicFailureException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CatastrophicFailureException"/> class.
    /// </summary>
    public CatastrophicFailureException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CatastrophicFailureException"/> class with a specified error message.
    /// </summary>
    /// <param name="aMessage">The message that describes the error.</param>
    public CatastrophicFailureException(string aMessage)
        : base(aMessage)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CatastrophicFailureException"/> class with a specified error message and inner exception.
    /// </summary>
    /// <param name="aMessage">The message that describes the error.</param>
    /// <param name="innerException">The inner exception.</param>
    public CatastrophicFailureException(string aMessage, Exception innerException)
        : base(aMessage, innerException)
    {
    }
}

