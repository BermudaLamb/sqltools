using System.Globalization;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.Visitors.SqlServer;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>
/// SQL text doesn't change with the current culture: th-TH counts years in the Buddhist
/// calendar, fi-FI writes times with dots, and de-DE writes decimals with a comma.
/// </summary>
[TestFixture]
public class CultureInvariantSqlTests
{
    private static readonly string[] Cultures = ["en-US", "de-DE", "fi-FI", "th-TH", "tr-TR"];

    private static T InCulture<T>(string name, Func<T> act)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
            return act();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    [TestCaseSource(nameof(Cultures))]
    public void DateLiteral_IsTheSameInEveryCulture(string culture)
    {
        var visitor = new CommandVisitor();

        Assert.Multiple(() =>
        {
            Assert.That(InCulture(culture, () => visitor.VisitDateTimeLiteralExpression(new DateTimeLiteralExpression(new DateTime(2026, 3, 5)))),
                Is.EqualTo("'2026-03-05'"));
            Assert.That(InCulture(culture, () => visitor.VisitDateTimeLiteralExpression(new DateTimeLiteralExpression(new DateTime(2026, 3, 5, 14, 30, 15, 250)))),
                Is.EqualTo("'2026-03-05 14:30:15.250'"));
        });
    }

    [TestCaseSource(nameof(Cultures))]
    public void NumberLiteral_IsTheSameInEveryCulture(string culture)
    {
        var visitor = new CommandVisitor();

        Assert.That(InCulture(culture, () => visitor.VisitNumberLiteralExpression(new NumberLiteralExpression(-1234.5m))), Is.EqualTo("-1234.5"));
    }

    [TestCaseSource(nameof(Cultures))]
    public void ParametersAsString_IsTheSameInEveryCulture(string culture)
    {
        QueryBreakdownCollection collection = [new QueryBreakdown("ID", "Orders", "Placed >= @Since AND Total > @Total")];
        collection.QueryBreakdowns[0].Parameters["Since"] = new DateTime(2026, 3, 5, 14, 30, 15);
        collection.QueryBreakdowns[0].Parameters["Total"] = 1.5m;

        var text = InCulture(culture, () => collection.GetParametersAsString());

        Assert.That(text, Is.EqualTo("@Since = '2026-03-05 14:30:15', @Total = 1.5"));
    }
}
