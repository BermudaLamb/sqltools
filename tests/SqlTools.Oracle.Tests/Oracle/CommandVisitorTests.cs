using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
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

    [Test]
    public void TableSource_IsDoubleQuoted() =>
        Assert.That(new CommandVisitor().VisitTableSource(new TableSource("EMPLOYEES", "HR")), Is.EqualTo("\"HR\".\"EMPLOYEES\""));
}
