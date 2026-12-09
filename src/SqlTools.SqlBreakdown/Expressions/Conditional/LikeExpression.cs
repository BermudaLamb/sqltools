using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Conditional;

/// <summary>
/// Tests whether a string expression matches a pattern using wildcards. Generates SQL
/// LIKE clause.
/// </summary>
/// <remarks>
/// LikeExpression enables pattern matching with SQL wildcards (% for any characters,
/// _ for single character). Supports case-sensitive and case-insensitive matching
/// depending on the SQL dialect and configuration.
/// </remarks>
/// <example>
/// <code language="csharp">
/// var productName = new GenericColumnExpression("ProductName", "Products");
///
/// // Match names starting with "Apple"
/// var appleProducts = new LikeExpression(
///     productName,
///     "Apple%"  // % matches any characters
/// );
/// // Generates: ProductName LIKE 'Apple%'
///
/// // Match phone numbers with pattern
/// var phone = new GenericColumnExpression("Phone", "Contacts");
/// var usPhones = new LikeExpression(
///     phone,
///     "(___) ___-____"  // _ matches single character
/// );
/// // Generates: Phone LIKE '(___) ___-____'
///
/// // Case-sensitive matching
/// var caseSensitive = new LikeExpression(
///     productName,
///     "APPLE%",
///     caseInsensitive: false
/// );
/// </code>
/// </example>
public class LikeExpression : BooleanExpression
{
    /// <summary>
    /// Subject to match. This is typically a VARCHAR, although some other data types can be used.
    /// </summary>
    public Expression Subject { get; }

    /// <summary>
    /// Pattern to match. This is typically a VARCHAR, although some other data types can be used.
    /// </summary>
    public Expression Pattern { get; }

    /// <summary>
    /// Gets whether string-matching is case sensitive or not
    /// </summary>
    public bool CaseInsensitive { get; }

    /// <summary>
    /// Constructor for <see cref="LikeExpression"/> with default case-insensitive
    /// matching.
    /// </summary>
    /// <param name="subject">
    /// Subject to match. This is typically a VARCHAR, although some other data types
    /// can be used.
    /// </param>
    /// <param name="pattern">
    /// Pattern to match. Use % for any characters, _ for single character.
    /// </param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var name = new GenericColumnExpression("ProductName", "Products");
    /// var filter = new LikeExpression(name, "Apple%");
    /// // Generates: ProductName LIKE 'Apple%'
    /// </code>
    /// </remarks>
    public LikeExpression(Expression subject, Expression pattern) : this(subject, pattern, true)
    {

    }

    /// <summary>
    /// Constructor for <see cref="LikeExpression"/> with configurable case sensitivity.
    /// </summary>
    /// <param name="subject">
    /// Subject to match. This is typically a VARCHAR, although some other data types
    /// can be used.
    /// </param>
    /// <param name="pattern">
    /// Pattern to match. Use % for any characters, _ for single character.
    /// </param>
    /// <param name="caseInsensitive">Whether string-matching is case-insensitive.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var name = new GenericColumnExpression("ProductName", "Products");
    /// var filter = new LikeExpression(name, "APPLE%", caseInsensitive: false);
    /// // Case-sensitive match
    /// </code>
    /// </remarks>
    public LikeExpression(Expression subject, Expression pattern, bool caseInsensitive)
    {
        Subject = subject;
        Pattern = pattern;
        CaseInsensitive = caseInsensitive;
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitLikeExpression(this);
    }
}

/// <summary>
/// Tests whether a string expression does NOT match a pattern using wildcards.
/// Generates SQL NOT LIKE clause.
/// </summary>
/// <remarks>
/// NotLikeExpression is the negation of <see cref="LikeExpression"/>. Matches when
/// the subject does not conform to the specified pattern.
/// </remarks>
public class NotLikeExpression : LikeExpression
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NotLikeExpression"/> class.
    /// </summary>
    /// <param name="subject">Subject to match.</param>
    /// <param name="pattern">Pattern to match against.</param>
    /// <remarks>
    /// Example:
    /// <code language="csharp">
    /// var name = new GenericColumnExpression("ProductName", "Products");
    /// var filter = new NotLikeExpression(name, "Test%");
    /// // Generates: ProductName NOT LIKE 'Test%'
    /// </code>
    /// </remarks>
    public NotLikeExpression(Expression subject, Expression pattern) : base(subject, pattern)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NotLikeExpression"/> class.
    /// </summary>
    /// <param name="subject">Subject to match.</param>
    /// <param name="pattern">Pattern to match against.</param>
    /// <param name="caseInsensitive">Whether matching is case-insensitive.</param>
    /// <remarks>
    /// Case-sensitive example:
    /// <code language="csharp">
    /// var filter = new NotLikeExpression(name, "TEST%", caseInsensitive: false);
    /// </code>
    /// </remarks>
    public NotLikeExpression(Expression subject, Expression pattern, bool caseInsensitive) : base(subject, pattern, caseInsensitive)
    {
    }

    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitNotLikeExpression(this);
    }
}

