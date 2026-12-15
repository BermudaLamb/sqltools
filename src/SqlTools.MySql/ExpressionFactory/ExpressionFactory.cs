namespace SqlTools.MySql.ExpressionFactory;

/// <summary>
/// MySQL-specific factory for boolean expressions and SQL filter conditions built from Filter objects (#178).
/// It is the SQL Server factory, for MySQL code to derive from; MySQL's own functions can be added here.
/// </summary>
public abstract class ExpressionFactory : SqlServer.ExpressionFactory.ExpressionFactory
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class, with the system's time.
    /// </summary>
    protected ExpressionFactory() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class.
    /// </summary>
    /// <param name="timeProvider">Gives the current time for relative date filters.</param>
    protected ExpressionFactory(TimeProvider timeProvider) : base(timeProvider)
    {
    }
}
