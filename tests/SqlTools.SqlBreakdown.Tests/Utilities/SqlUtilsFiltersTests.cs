using SqlTools.SqlBreakdown.Enums.SQL;
using SqlTools.SqlBreakdown.Exceptions;
using SqlTools.SqlBreakdown.Interfaces.Core;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="SqlUtils.GetFilterSql"/> and the not-yet-converted members of SqlUtils.Filters.cs (#136).
/// Parameter names are random, so each test reads the name back from the filter.
/// </summary>
[TestFixture]
public class SqlUtilsFiltersTests
{
    private static string OnlyParameter(ISql filter) => filter.ParameterValues.Keys.Single();

    [TestCase(FilterOperation.Contains, "Name like {0}", "%abc%")]
    [TestCase(FilterOperation.NotContains, "Name not like {0}", "%abc%")]
    [TestCase(FilterOperation.StartsWith, "Name like {0}", "abc%")]
    [TestCase(FilterOperation.DoesNotStartWith, "Name not like {0}", "abc%")]
    [TestCase(FilterOperation.EndsWith, "Name like {0}", "%abc")]
    [TestCase(FilterOperation.Equal, "Name = {0}", "abc")]
    [TestCase(FilterOperation.EqualNumeric, "Name = {0}", "abc")]
    [TestCase(FilterOperation.NotEqual, "Name <> {0}", "abc")]
    [TestCase(FilterOperation.NotEqualNumeric, "Name <> {0}", "abc")]
    public void GetFilterSql_TextOperation_WritesTheExpressionAndValue(FilterOperation operation, string expressionFormat, string expectedValue)
    {
        ISql filter = SqlUtils.GetFilterSql("Name", operation, "abc");
        string param = OnlyParameter(filter);

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo(string.Format(expressionFormat, param)));
            Assert.That(filter.ParameterValues[param], Is.EqualTo(expectedValue));
        });
    }

    [TestCase(FilterOperation.GreaterThan, "Total > {0}")]
    [TestCase(FilterOperation.GreaterThanEqualTo, "Total >= {0}")]
    [TestCase(FilterOperation.LessThan, "Total < {0}")]
    [TestCase(FilterOperation.LessThanEqualTo, "Total <= {0}")]
    public void GetFilterSql_ComparisonOperation_PassesTheValueAsDouble(FilterOperation operation, string expressionFormat)
    {
        ISql filter = SqlUtils.GetFilterSql("Total", operation, "5");
        string param = OnlyParameter(filter);

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo(string.Format(expressionFormat, param)));
            Assert.That(filter.ParameterValues[param], Is.EqualTo(5.0));
        });
    }

    [Test]
    public void GetFilterSql_ComparisonWithNonNumericValue_PassesZero()
    {
        ISql filter = SqlUtils.GetFilterSql("Total", FilterOperation.GreaterThan, "abc");

        Assert.That(filter.ParameterValues[OnlyParameter(filter)], Is.EqualTo(0.0));
    }

    [Test]
    public void GetFilterSql_ParameterName_IsATranslatedGuid()
    {
        string param = OnlyParameter(SqlUtils.GetFilterSql("Name", FilterOperation.Equal, "abc"));

        Assert.Multiple(() =>
        {
            Assert.That(param, Does.StartWith("@g"));
            Assert.That(GuidUtils.UnTranslateGuid(param.Substring(1)), Is.Not.EqualTo(Guid.Empty));
        });
    }

    [Test]
    public void GetFilterSql_InWithSeveralValues_UsesTheCsvTableFunction()
    {
        ISql filter = SqlUtils.GetFilterSql("Id", FilterOperation.In, "1,2");
        string param = OnlyParameter(filter);

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo($"Id in (Select Val From dbo.ConvertCSValuesToTable({param}, ','))"));
            Assert.That(filter.ParameterValues[param], Is.EqualTo("1,2"));
        });
    }

    [Test]
    public void GetFilterSql_InWithOneValue_BecomesEqual()
    {
        ISql filter = SqlUtils.GetFilterSql("Id", FilterOperation.In, "1");
        string param = OnlyParameter(filter);

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo($"Id = {param}"));
            Assert.That(filter.ParameterValues[param], Is.EqualTo("1"));
        });
    }

    [TestCase(FilterOperation.NotIn)]
    [TestCase(FilterOperation.Exclude)]
    public void GetFilterSql_NotInOrExclude_UsesTheCsvTableFunction(FilterOperation operation)
    {
        ISql filter = SqlUtils.GetFilterSql("Id", operation, "1");
        string param = OnlyParameter(filter);

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo($"Id not in (Select Val From dbo.ConvertCSValuesToTable({param}, ','))"));
            Assert.That(filter.ParameterValues[param], Is.EqualTo("1"));
        });
    }

    [Test]
    public void GetFilterSql_BetweenTwoValues_UsesTwoParameters()
    {
        ISql filter = SqlUtils.GetFilterSql("Total", FilterOperation.Between, "1, 9");
        string[] parameters = filter.ParameterValues.Keys.ToArray();

        Assert.That(parameters, Has.Length.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo($"Total between {parameters[0]} and {parameters[1]}"));
            Assert.That(filter.ParameterValues[parameters[0]], Is.EqualTo("1"));
            Assert.That(filter.ParameterValues[parameters[1]], Is.EqualTo("9"));
        });
    }

    [Test]
    public void GetFilterSql_NotBetweenTwoValues_UsesTwoParameters()
    {
        ISql filter = SqlUtils.GetFilterSql("Total", FilterOperation.NotBetween, "1,9");
        string[] parameters = filter.ParameterValues.Keys.ToArray();

        Assert.That(parameters, Has.Length.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo($"Total not between {parameters[0]} and {parameters[1]}"));
            Assert.That(filter.ParameterValues[parameters[0]], Is.EqualTo("1"));
            Assert.That(filter.ParameterValues[parameters[1]], Is.EqualTo("9"));
        });
    }

    [TestCase(FilterOperation.Between)]
    [TestCase(FilterOperation.NotBetween)]
    [TestCase(FilterOperation.BetweenDates)]
    public void GetFilterSql_BetweenWithoutTwoValues_MatchesNothing(FilterOperation operation)
    {
        ISql filter = SqlUtils.GetFilterSql("Total", operation, "1");

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo("0 = 1"));
            Assert.That(filter.ParameterValues, Is.Empty);
        });
    }

    [Test]
    public void GetFilterSql_BetweenDateFilter_WritesOnePairPerTwoValues()
    {
        ISql filter = SqlUtils.GetFilterSql("DateCol", FilterOperation.BetweenDateFilter, "d1,fy1,d2,fy2");
        string[] p = filter.ParameterValues.Keys.ToArray();

        Assert.That(p, Has.Length.EqualTo(4));
        Assert.Multiple(() =>
        {
            Assert.That(
                filter.SqlExpression,
                Is.EqualTo($"((DateCol = {p[0]} and FISCAL_YEAR.[FiscalYearID] = {p[1]}) or (DateCol = {p[2]} and FISCAL_YEAR.[FiscalYearID] = {p[3]}))"));
            Assert.That(filter.ParameterValues.Values, Is.EqualTo(new object[] { "d1", "fy1", "d2", "fy2" }));
        });
    }

    [Test]
    public void GetFilterSql_UnsupportedOperation_ThrowsNotImplementedEnumValueException()
    {
        Assert.That(
            () => SqlUtils.GetFilterSql("Name", FilterOperation.BetweenStrings, "a,b"),
            Throws.TypeOf<NotImplementedEnumValueException<FilterOperation>>());
    }

    [Test]
    public void UpdateDimMemPermSet_Always_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.UpdateDimMemPermSet(1, "Id", "Framework", "Dim", "P"), Throws.TypeOf<NotImplementedException>());
    }

    [Test]
    public void IsViewBacked_Always_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.IsViewBacked("dbo", "View"), Throws.TypeOf<NotImplementedException>());
    }

    [Test]
    public void IsTableBacked_Always_ThrowsNotImplementedException()
    {
        Assert.That(() => SqlUtils.IsTableBacked("dbo", "Table"), Throws.TypeOf<NotImplementedException>());
    }
}
