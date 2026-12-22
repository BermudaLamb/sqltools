namespace SqlTools.Redshift.ExpressionFactory;

/// <summary>
/// Redshift's base class for factories that create filter expressions from Filter objects (#182). It adds nothing to
/// PostgreSQL's yet.
/// </summary>
public abstract class ExpressionFactory : PostgreSql.ExpressionFactory.ExpressionFactory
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
}
