using System.Globalization;
using SqlTools.Breakdowns.Snowflake;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>
/// Parameter values written as SQL don't change with the current culture: th-TH counts years
/// in the Buddhist calendar, fi-FI writes times with dots, and de-DE writes decimals with a comma.
/// </summary>
[TestFixture]
public class CultureInvariantParameterTests
{
    [TestCase("en-US")]
    [TestCase("de-DE")]
    [TestCase("fi-FI")]
    [TestCase("th-TH")]
    [TestCase("tr-TR")]
    public void ParametersAsString_IsTheSameInEveryCulture(string culture)
    {
        QueryBreakdownCollection collection = [new QueryBreakdown("ID", "ORDERS", "PLACED >= :Since AND TOTAL > :Total")];
        collection.QueryBreakdowns[0].Parameters["Since"] = new DateTime(2026, 3, 5, 14, 30, 15);
        collection.QueryBreakdowns[0].Parameters["Stamp"] = new DateTimeOffset(2026, 3, 5, 14, 30, 15, TimeSpan.Zero);
        collection.QueryBreakdowns[0].Parameters["Total"] = 1.5m;

        var saved = CultureInfo.CurrentCulture;
        string text;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            text = collection.GetParametersAsString();
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }

        Assert.That(text.ReplaceLineEndings("\n"), Is.EqualTo(":Since = '2026-03-05 14:30:15',\n:Stamp = '2026-03-05 14:30:15',\n:Total = 1.5"));
    }
}
