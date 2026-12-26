using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Conditional;
using SqlTools.Query;
using SqlTools.SqlBreakdown.Tests.RegisteredTables;
using SqlTools.Visitors.Snowflake;
using ExpressionFactoryBase = SqlTools.SqlServer.ExpressionFactory.ExpressionFactory;

namespace SqlTools.SqlBreakdown.Tests.ExpressionTests;

/// <summary>
/// Test implementation of ExpressionFactory for unit testing.
/// Uses July 1 as the fiscal year start date, and a fixed clock (<see cref="Now"/>)
/// so timeframe filters don't depend on the day the tests run.
/// </summary>
internal class TestExpressionFactory : ExpressionFactoryBase
{
    /// <summary>The instant the factory treats as "now".</summary>
    public static readonly DateTimeOffset Now = new(2026, 3, 15, 12, 0, 0, TimeSpan.Zero);

    public TestExpressionFactory() : base(new FixedTime(Now))
    {
    }

    protected override DateTime GetCurrentFiscalYearStart()
    {
        return new DateTime(Now.Year, 7, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    protected override RegisteredTableColumnExpression GetColumnExpression(int dataColumnId)
    {
        return RegisteredTableColumns.GetColumn(dataColumnId);
    }

    // Public wrappers for testing protected methods
    public new BooleanExpression CreateBooleanExpression(Filter filter) => base.CreateBooleanExpression(filter);
    public static new Expression GetFiscalYearMonthExpression(Expression dateColumnExpr, int fiscalYearStartMonth, int fiscalYearStartDay)
        => ExpressionFactoryBase.GetFiscalYearMonthExpression(dateColumnExpr, fiscalYearStartMonth, fiscalYearStartDay);
}

/// <summary>
/// Base class for expression tests with common setup.
/// </summary>
public abstract class ExpressionTestsBase
{
    protected RegisteredTableSource _table = null!;
    protected RegisteredTableColumnExpression _nameColumnExp = null!;
    protected RegisteredTableColumnExpression _revenueColumnExp = null!;
    protected RegisteredTableColumnExpression _costColumnExp = null!;
    protected RegisteredTableColumnExpression _dischargeDateColumnExp = null!;
    protected CommandVisitor _sqlVisitor = null!;

    [SetUp]
    public void SetUp()
    {
        _table = new RegisteredTableSource(101, "CLIENT_DSS", "FACT_PATIENT_ENCOUNTER_SUMMARY", "PES");
        _nameColumnExp = new RegisteredTableColumnExpression(1, "DEPARTMENT_NAME", _table);
        _revenueColumnExp = new RegisteredTableColumnExpression(2, "NET_REVENUE", _table);
        _costColumnExp = new RegisteredTableColumnExpression(3, "COST", _table);
        _dischargeDateColumnExp = new RegisteredTableColumnExpression(4, "DISCHARGE_DATE", _table);
        _sqlVisitor = new CommandVisitor();
    }

    /// <summary>
    /// Executes an expression test case with arrange, act, and assert phases.
    /// </summary>
    /// <param name="testCase">The test case to execute.</param>
    protected static void ExecuteExpressionTest(ExpressionTestCase testCase)
    {
        // Arrange
        var visitor = new CommandVisitor();
        var arrange = testCase.Arrange;

        // Act
        var result = testCase.Act(arrange, visitor);

        // Assert
        Assert.That(testCase.Assertions(result));
    }
}
