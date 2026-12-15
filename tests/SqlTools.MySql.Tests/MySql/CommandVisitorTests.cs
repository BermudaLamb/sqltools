using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Visitors.MySql;

namespace SqlTools.MySql.Tests;

/// <summary>
/// #178: expressions written with MySQL's backtick names, @name parameters, TRUE and FALSE, and escaped strings.
/// </summary>
[TestFixture]
public class CommandVisitorTests
{
    [TestCase("dept", "@dept")]
    [TestCase("@dept", "@dept")]
    [TestCase(":dept", "@dept")]
    public void Parameter_IsAUserVariable(string name, string expected) =>
        Assert.That(new ParameterExpression(name).Accept(new CommandVisitor()), Is.EqualTo(expected));

    [Test]
    public void TableSource_IsInBackticks() =>
        Assert.That(new CommandVisitor().VisitTableSource(new TableSource("orders", "sales")), Is.EqualTo("`sales`.`orders`"));

    [Test]
    public void Name_WithABacktick_HasItDoubled() =>
        Assert.That(new GenericColumnExpression("a`b", "t").Accept(new CommandVisitor()), Is.EqualTo("`t`.`a``b`"));

    [TestCase(true, "TRUE")]
    [TestCase(false, "FALSE")]
    public void Boolean_IsTrueOrFalse(bool value, string expected) =>
        Assert.That(new BooleanLiteralExpression(value).Accept(new CommandVisitor()), Is.EqualTo(expected));

    [Test]
    public void String_EscapesBackslashesAndQuotes() =>
        Assert.That(new StringLiteralExpression("it's a\\b").Accept(new CommandVisitor()), Is.EqualTo("'it''s a\\\\b'"));
}
