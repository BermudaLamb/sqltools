namespace SqlTools.Snowflake.ExpressionFactory;

/// <summary>
/// Snowflake-specific factory class for creating boolean expressions and SQL filter conditions from Filter objects.
/// Inherits from the SQL Server implementation and extends it with Snowflake-specific syntax support.
/// </summary>
public abstract class ExpressionFactory : SqlServer.ExpressionFactory.ExpressionFactory
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class with the default system time provider.
    /// </summary>
    protected ExpressionFactory() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpressionFactory"/> class with the specified time provider.
    /// </summary>
    /// <param name="timeProvider">The time provider implementation for date/time operations.</param>
    protected ExpressionFactory(TimeProvider timeProvider) : base(timeProvider)
    {
    }

    // Snowflake-specific expression methods can be added here as needed
    // For example, support for Snowflake-specific date functions, parameter syntax (@param and :param), etc.
}
