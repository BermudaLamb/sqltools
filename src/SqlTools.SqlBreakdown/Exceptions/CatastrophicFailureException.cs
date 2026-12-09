using System.Runtime.Serialization;

namespace SqlTools.SqlBreakdown.Exceptions;

/// <summary>
/// Exception thrown when a catastrophic failure occurs that should not be recoverable.
/// </summary>
[Serializable]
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

    /// <summary>
    /// Initializes a new instance of the <see cref="CatastrophicFailureException"/> class with serialized data.
    /// </summary>
    /// <param name="info">The serialization info.</param>
    /// <param name="context">The streaming context.</param>
#pragma warning disable SYSLIB0051 // Type or member is obsolete - Required for ISerializable pattern
    protected CatastrophicFailureException(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
    }
#pragma warning restore SYSLIB0051
}

