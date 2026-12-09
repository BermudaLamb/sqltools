namespace SqlTools.Breakdowns.LinqToSql;

/// <summary>
/// C# that <see cref="LinqQueryBreakdown.Parse(string)"/> or <see cref="QueryBreakdownCode.Parse(string)"/>
/// can't read: a syntax error, or syntax outside what they accept. The message starts with the line,
/// as in <c>Line 4: File.Exists isn't allowed here.</c>
/// </summary>
public sealed class CSharpQueryException : FormatException
{
    /// <summary>Initializes a new instance of the <see cref="CSharpQueryException"/> class.</summary>
    public CSharpQueryException()
    {
        Reason = Message;
    }

    /// <summary>Initializes a new instance of the <see cref="CSharpQueryException"/> class with a message and no line.</summary>
    /// <param name="message">What's wrong.</param>
    public CSharpQueryException(string message) : base(message)
    {
        Reason = message;
    }

    /// <summary>Initializes a new instance of the <see cref="CSharpQueryException"/> class with a message and its cause.</summary>
    /// <param name="message">What's wrong.</param>
    /// <param name="innerException">The cause.</param>
    public CSharpQueryException(string message, Exception innerException) : base(message, innerException)
    {
        Reason = message;
    }

    /// <summary>Initializes a new instance of the <see cref="CSharpQueryException"/> class for a line of the C#.</summary>
    /// <param name="line">The line, counted from 1, or 0 when it isn't about one line.</param>
    /// <param name="reason">What's wrong, without the line.</param>
    public CSharpQueryException(int line, string reason) : base(line > 0 ? $"Line {line}: {reason}" : reason)
    {
        Line = line;
        Reason = reason;
    }

    /// <summary>The line the problem is on, counted from 1, or 0 when it isn't about one line.</summary>
    public int Line { get; }

    /// <summary>What's wrong, without the line.</summary>
    public string Reason { get; }
}
