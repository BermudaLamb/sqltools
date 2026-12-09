using SqlTools.SqlBreakdown.Interfaces.Core;

namespace SqlTools.SqlBreakdown.Expressions.Literals;

/// <summary>
/// Represents a symbolic operator or keyword in a SQL expression.
/// Used for database-specific operators that don't have corresponding C# operator overloads.
/// </summary>
/// <remarks>
/// SymbolLiteralExpression stores SQL operators and symbols such as PostgreSQL operators (arrow, concat, range, bitwise shift),
/// comparison operators (equal, not-equal, less-or-equal, greater-or-equal), and SQL keywords (AS, WHEN, THEN, ELSE, etc)
/// </remarks>
/// <example>
/// <code language="csharp">
/// // PostgreSQL hstore operator
/// var arrow = new SymbolLiteralExpression("=&gt;");
///
/// // Concatenation operator
/// var concat = new SymbolLiteralExpression("||");
///
/// // Range operator
/// var range = new SymbolLiteralExpression("..");
/// </code>
/// </example>
public class SymbolLiteralExpression : LiteralValueExpression<string>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SymbolLiteralExpression"/> class.
    /// </summary>
    /// <param name="symbol">The symbolic operator or keyword.</param>
    public SymbolLiteralExpression(string symbol) : base(symbol)
    {
    }

    /// <summary>
    /// Accepts a visitor to process this expression using the visitor pattern.
    /// </summary>
    /// <typeparam name="T">The return type of the visitor.</typeparam>
    /// <param name="visitor">The visitor that will process this expression.</param>
    /// <returns>The result of the visitor's processing of this expression.</returns>
    public override T Accept<T>(IVisitor<T> visitor)
    {
        return visitor.VisitSymbolLiteralExpression(this);
    }
}

