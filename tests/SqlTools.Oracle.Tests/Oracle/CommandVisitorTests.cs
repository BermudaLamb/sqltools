using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Visitors.Oracle;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: expressions written with Oracle's double-quoted names and :name bind parameters.
/// </summary>
[TestFixture]
public class CommandVisitorTests
{
    [TestCase("EmployeeId", ":EmployeeId")]
    [TestCase("@EmployeeId", ":EmployeeId")]
    [TestCase(":EmployeeId", ":EmployeeId")]
    public void Parameter_IsABindParameter(string name, string expected) =>
        Assert.That(new ParameterExpression(name).Accept(new CommandVisitor()), Is.EqualTo(expected));

    [TestCase("2024-07-01", "DATE '2024-07-01'")]
    [TestCase("2024-07-01T10:30:05.250", "TIMESTAMP '2024-07-01 10:30:05.250'")]
    public void Date_IsALiteralThatNeedsNoSessionFormat(string date, string expected)
    {
        // #228: '2024-07-01' is read with the session's format, usually DD-MON-RR.
        var value = DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture);

        Assert.That(new DateTimeLiteralExpression(value).Accept(new CommandVisitor()), Is.EqualTo(expected));
    }

    [Test]
    public void TableSource_IsDoubleQuoted() =>
        Assert.That(new CommandVisitor().VisitTableSource(new TableSource("EMPLOYEES", "HR")), Is.EqualTo("\"HR\".\"EMPLOYEES\""));
}
