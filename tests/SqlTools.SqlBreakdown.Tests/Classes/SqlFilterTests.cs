using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Tests.Classes;

/// <summary>
/// <see cref="SqlFilter"/> (#136): building a filter, combining filters, and the debug output.
/// </summary>
[TestFixture]
public class SqlFilterTests
{
    private static readonly string NL = Environment.NewLine;

    [Test]
    public void Constructor_Default_IsEmpty()
    {
        var filter = new SqlFilter();

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.Empty);
            Assert.That(filter.ParameterValues, Is.Empty);
        });
    }

    [Test]
    public void Constructor_WithNameValuePairs_AddsEachParameter()
    {
        var filter = new SqlFilter("a = @a AND b = @b", "@a", 1, "@b", "x");

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo("a = @a AND b = @b"));
            Assert.That(filter.ParameterValues, Has.Count.EqualTo(2));
            Assert.That(filter.ParameterValues["@a"], Is.EqualTo(1));
            Assert.That(filter.ParameterValues["@b"], Is.EqualTo("x"));
        });
    }

    [Test]
    public void Constructor_WithAnOddNumberOfArguments_Throws() =>
        Assert.Throws<InvalidOperationException>(() => _ = new SqlFilter("a = @a", "@a"));

    [Test]
    public void Constructor_Copy_CopiesTheExpressionAndAnIndependentParameterSet()
    {
        var original = new SqlFilter("a = @a", "@a", 1);

        var copy = new SqlFilter(original);
        copy.AddParameter("@b", 2);

        Assert.Multiple(() =>
        {
            Assert.That(copy.SqlExpression, Is.EqualTo("a = @a"));
            Assert.That(copy.ParameterValues, Has.Count.EqualTo(2));
            Assert.That(original.ParameterValues, Has.Count.EqualTo(1));
            Assert.That(copy.ParameterValues, Is.Not.SameAs(original.ParameterValues));
        });
    }

    [Test]
    public void SqlExpression_Set_ReplacesTheExpression()
    {
        var filter = new SqlFilter("a = 1");

        filter.SqlExpression = "b = 2";

        Assert.That(filter.SqlExpression, Is.EqualTo("b = 2"));
    }

    [Test]
    public void Append_AddsToTheEndOfTheExpression()
    {
        var filter = new SqlFilter("a = 1");

        filter.Append(" AND b = 2");

        Assert.That(filter.SqlExpression, Is.EqualTo("a = 1 AND b = 2"));
    }

    [Test]
    public void AddParameter_SameNameTwice_Throws()
    {
        var filter = new SqlFilter();
        filter.AddParameter("@a", 1);

        Assert.Throws<ArgumentException>(() => filter.AddParameter("@a", 2));
    }

    // ---- AndAnotherFilter ----

    [Test]
    public void AndAnotherFilter_OnAnEmptyFilter_TakesTheOtherExpression()
    {
        var filter = new SqlFilter();

        filter.AndAnotherFilter(new SqlFilter("b = @b", "@b", 2));

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo("b = @b"));
            Assert.That(filter.ParameterValues["@b"], Is.EqualTo(2));
        });
    }

    [Test]
    public void AndAnotherFilter_OnAFilledFilter_WrapsBothInParentheses()
    {
        var filter = new SqlFilter("a = @a", "@a", 1);

        filter.AndAnotherFilter(new SqlFilter("b = @b", "@b", 2));

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo("(a = @a) AND (b = @b)"));
            Assert.That(filter.ParameterValues.Keys, Is.EqualTo(new[] { "@a", "@b" }));
        });
    }

    [Test]
    public void AndAnotherFilter_SameParameterSameValue_IsAllowed()
    {
        var filter = new SqlFilter("a = @a", "@a", 1);

        filter.AndAnotherFilter(new SqlFilter("c = @a", "@a", 1));

        Assert.Multiple(() =>
        {
            Assert.That(filter.SqlExpression, Is.EqualTo("(a = @a) AND (c = @a)"));
            Assert.That(filter.ParameterValues, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void AndAnotherFilter_SameParameterDifferentValue_Throws()
    {
        var filter = new SqlFilter("a = @a", "@a", 1);

        Assert.Throws<InvalidOperationException>(() => filter.AndAnotherFilter(new SqlFilter("c = @a", "@a", 2)));
    }

    // ---- Debug output ----

    [Test]
    public void GetAllDebugInfo_DeclaresAndSetsEachParameter_ThenTheExpression()
    {
        var filter = new SqlFilter("a = @a AND b = @b", "@a", 1);
        filter.AddParameter("@b", null!);

        var expected =
            "DECLARE @a nvarchar(max)" + NL +
            "SET @a = '1'" + NL +
            "DECLARE @b nvarchar(max)" + NL +
            "SET @b = null" + NL +
            NL +
            "a = @a AND b = @b";

        Assert.That(filter.GetAllDebugInfo(), Is.EqualTo(expected));
    }

    [Test]
    public void PrintAllDebugInfo_DoesNotThrow()
    {
        var filter = new SqlFilter("a = @a", "@a", 1);

        Assert.DoesNotThrow(filter.PrintAllDebugInfo);
    }
}
