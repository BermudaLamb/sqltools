using SqlTools.Breakdowns.LinqToSql;
using SqlServerQuery = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.LinqToSql.Tests;

/// <summary>
/// Each SQL expression the LINQ writer knows, as the C# it becomes, and the ones it refuses (#68, #102).
/// </summary>
[TestFixture]
public class SqlExpressionsAsCSharpTests
{
    private static LinqCode Code(string sql) => SqlServerQuery.Parse(sql).ToLinq();

    private static string Linq(string sql) => Code(sql).Code.ReplaceLineEndings("\n");

    // Conditions that read the same in WHERE and inside a CASE in SELECT.
    private static readonly object[] Conditions =
    [
        // NOT, = NULL, booleans, negation, concatenation, and AND under NOT (a top-level AND is split into lines).
        new object[] { "NOT c.Active = 1", "!(c.Active == 1)" },
        new object[] { "c.Email = NULL", "c.Email == null" },
        new object[] { "NULL <> c.Email", "c.Email != null" },
        new object[] { "c.Active = TRUE", "c.Active == true" },
        new object[] { "c.Score > -c.Penalty", "c.Score > -c.Penalty" },
        new object[] { "c.First || c.Last = 'AB'", "c.First + c.Last == \"AB\"" },
        new object[] { "NOT (c.A = 1 AND c.B = 2)", "!(c.A == 1 && c.B == 2)" },
        new object[] { "c.Region NOT IN ('N', 'S')", "(c.Region != \"N\" && c.Region != \"S\")" },
        new object[] { "c.Age NOT BETWEEN 18 AND 65", "(c.Age < 18 || c.Age > 65)" },

        // LIKE with a parameter, and with no wildcard.
        new object[] { "c.Name LIKE @term + '%'", "c.Name.StartsWith(term)" },
        new object[] { "c.Name LIKE '%' + @term + '%'", "c.Name.Contains(term)" },
        new object[] { "c.Name LIKE CONCAT('%', @term)", "c.Name.EndsWith(term)" },
        new object[] { "c.Name LIKE 'Smith'", "c.Name == \"Smith\"" },

        // CASE, searched and simple.
        new object[] { "CASE WHEN c.Total > 100 THEN 1 ELSE 0 END = 1", "(c.Total > 100 ? 1 : 0) == 1" },
        new object[] { "CASE c.Region WHEN 'N' THEN 'North' END = 'North'", "(c.Region == \"N\" ? \"North\" : null) == \"North\"" },

        // CAST to each kind of type.
        new object[] { "CAST(c.Total AS INT) > 1", "(int)c.Total > 1" },
        new object[] { "CAST(c.Total AS BIGINT) > 1", "(long)c.Total > 1" },
        new object[] { "CAST(c.Total AS DECIMAL(10, 2)) > 1", "(decimal)c.Total > 1" },
        new object[] { "CAST(c.Total AS FLOAT) > 1.5", "(double)c.Total > 1.5m" },
        new object[] { "CAST(c.Flag AS BIT) = 1", "(bool)c.Flag == 1" },
        new object[] { "CAST(c.Joined AS DATE) = @day", "c.Joined.Date == day" },
        new object[] { "CAST(c.Joined AS DATETIME2) > @since", "(DateTime)c.Joined > since" },
        new object[] { "CAST(c.Code AS VARCHAR(10)) = 'A'", "c.Code.ToString() == \"A\"" },

        // Text functions.
        new object[] { "LOWER(c.Name) = 'x'", "c.Name.ToLower() == \"x\"" },
        new object[] { "TRIM(c.Name) = 'x'", "c.Name.Trim() == \"x\"" },
        new object[] { "LTRIM(c.Name) = 'x'", "c.Name.TrimStart() == \"x\"" },
        new object[] { "RTRIM(c.Name) = 'x'", "c.Name.TrimEnd() == \"x\"" },
        new object[] { "LEN(c.Name) > 3", "c.Name.Length > 3" },
        new object[] { "SUBSTRING(c.Code, 2, 3) = 'AB'", "c.Code.Substring(1, 3) == \"AB\"" },
        new object[] { "SUBSTRING(c.Code, @start, 2) = 'AB'", "c.Code.Substring(start - 1, 2) == \"AB\"" },
        new object[] { "LEFT(c.Code, 2) = 'AB'", "c.Code.Substring(0, 2) == \"AB\"" },
        new object[] { "REPLACE(c.Code, '-', '') = 'AB'", "c.Code.Replace(\"-\", \"\") == \"AB\"" },
        new object[] { "CONCAT(c.First, ' ', c.Last) = 'A B'", "c.First + \" \" + c.Last == \"A B\"" },

        // Number functions.
        new object[] { "ABS(c.Delta) > 5", "Math.Abs(c.Delta) > 5" },
        new object[] { "ROUND(c.Total, 2) = 10.5", "Math.Round(c.Total, 2) == 10.5m" },
        new object[] { "ROUND(c.Total) = 10", "Math.Round(c.Total) == 10" },
        new object[] { "FLOOR(c.Total) = 3", "Math.Floor(c.Total) == 3" },
        new object[] { "CEILING(c.Total) = 4", "Math.Ceiling(c.Total) == 4" },

        // Dates.
        new object[] { "MONTH(c.Joined) = 1", "c.Joined.Month == 1" },
        new object[] { "DAY(c.Joined) = 1", "c.Joined.Day == 1" },
        new object[] { "c.Joined < GETUTCDATE()", "c.Joined < DateTime.UtcNow" },
        new object[] { "c.Joined < CURRENT_TIMESTAMP", "c.Joined < DateTime.Now" },
        new object[] { "c.Joined < CURRENT_DATE", "c.Joined < DateTime.Today" },
        new object[] { "c.Joined < DATEADD(year, 1, @since)", "c.Joined < since.AddYears(1)" },
        new object[] { "c.Joined < DATEADD(month, 1, @since)", "c.Joined < since.AddMonths(1)" },
        new object[] { "c.Joined < DATEADD(hour, 1, @since)", "c.Joined < since.AddHours(1)" },
        new object[] { "c.Joined < DATEADD(minute, 1, @since)", "c.Joined < since.AddMinutes(1)" },
        new object[] { "c.Joined < DATEADD(second, 1, @since)", "c.Joined < since.AddSeconds(1)" },
        new object[] { "DATEPART(year, c.Joined) = 2024", "c.Joined.Year == 2024" },
        new object[] { "DATEPART(month, c.Joined) = 1", "c.Joined.Month == 1" },
        new object[] { "DATEPART(day, c.Joined) = 1", "c.Joined.Day == 1" },
        new object[] { "DATEPART(hour, c.Joined) = 9", "c.Joined.Hour == 9" },
        new object[] { "DATEPART(minute, c.Joined) = 30", "c.Joined.Minute == 30" },
        new object[] { "DATEPART(second, c.Joined) = 0", "c.Joined.Second == 0" },
        new object[] { "DATEPART(dayofyear, c.Joined) = 1", "c.Joined.DayOfYear == 1" },
    ];

    [TestCaseSource(nameof(Conditions))]
    public void Writes_a_condition_in_WHERE(string condition, string expected)
    {
        var code = Linq($"SELECT c.Name FROM Customers c WHERE {condition}");

        Assert.That(code, Does.Contain($"    where {expected}\n"));
    }

    [TestCaseSource(nameof(Conditions))]
    public void Writes_a_condition_inside_a_CASE_in_SELECT(string condition, string expected)
    {
        var code = Linq($"SELECT CASE WHEN {condition} THEN 1 ELSE 0 END AS Flag FROM Customers c");

        Assert.That(code, Does.Contain($"Flag = {expected} ? 1 : 0"));
    }

    [TestCase("AVG(c.Total) > 10", "g.Average(c => c.Total) > 10")]
    [TestCase("MIN(c.Total) > 1", "g.Min(c => c.Total) > 1")]
    [TestCase("MAX(c.Total) < 100", "g.Max(c => c.Total) < 100")]
    [TestCase("COUNT(DISTINCT c.City) > 2", "g.Select(c => c.City).Distinct().Count() > 2")]
    [TestCase("COUNT(1) > 2", "g.Count() > 2")]
    public void Writes_an_aggregate_in_HAVING(string condition, string expected)
    {
        var code = Linq($"SELECT c.Region FROM Customers c GROUP BY c.Region HAVING {condition}");

        Assert.That(code, Does.Contain($"    where {expected}\n"));
    }

    [TestCase("c.Name LIKE 'A_B'", "LIKE with _ or % inside the pattern has no LINQ form")]
    [TestCase("c.Name LIKE @term", "LIKE with a pattern from a parameter has no LINQ form")]
    [TestCase("c.Name LIKE '%' + c.First + c.Last", "LIKE with this pattern has no LINQ form")]
    [TestCase("CAST(c.Doc AS XML) = 'x'", "CAST to XML has no LINQ form")]
    [TestCase("SOUNDEX(c.Name) = 'x'", "SOUNDEX(…) has no LINQ form here")]
    [TestCase("DATEADD(week, 1, c.Joined) > @since", "DATEADD by weeks: write AddDays(7 * n)")]
    [TestCase("DATEADD(quarter, 1, c.Joined) > @since", "DATEADD with this date part has no LINQ form")]
    [TestCase("DATEPART(weekday, c.Joined) = 1", "DATEPART with this date part has no LINQ form")]
    [TestCase("EXISTS (SELECT 1 FROM Orders o WHERE o.CustomerId = c.Id)", "EXISTS reads a subquery")]
    [TestCase("c.Id IN (SELECT o.CustomerId FROM Orders o)", "IN reads a subquery")]
    public void A_WHERE_condition_with_no_LINQ_form_is_noted(string condition, string why)
    {
        var code = Code($"SELECT c.Name FROM Customers c WHERE {condition}");

        Assert.Multiple(() =>
        {
            Assert.That(code.IsComplete, Is.False);
            Assert.That(code.NotInLinq, Has.Some.Contains(why));
        });
    }

    [TestCase("c.Name = 'x'", "c.Name isn't in the GROUP BY")]
    [TestCase("SUM(*) > 1", "SUM(*) has no LINQ form")]
    public void A_HAVING_condition_with_no_LINQ_form_is_noted(string condition, string why)
    {
        var code = Code($"SELECT c.Region FROM Customers c GROUP BY c.Region HAVING {condition}");

        Assert.That(code.NotInLinq, Has.Some.Contains(why));
    }
}
