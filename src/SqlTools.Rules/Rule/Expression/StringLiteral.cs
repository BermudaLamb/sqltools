namespace SqlTools.Rules.Rule.Expression;

/// <summary>
/// Represents a string literal value in a rule expression.
/// </summary>
public class StringLiteral : Literal<string>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StringLiteral"/> class.
    /// </summary>
    /// <param name="value">The string value.</param>
    public StringLiteral(string value) : base(value) { }
}
