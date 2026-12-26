namespace SqlTools.Query;

/// <summary>A <see cref="QueryConfig"/> that can't be written as SQL, and why, in words a person can act on.</summary>
public sealed class QuerySqlException : Exception
{
    public QuerySqlException()
    {
    }

    public QuerySqlException(string message) : base(message)
    {
    }

    public QuerySqlException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
