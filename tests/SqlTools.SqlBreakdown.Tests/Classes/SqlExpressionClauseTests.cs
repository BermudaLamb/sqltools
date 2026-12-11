using SqlTools.SqlBreakdown.Classes;
using SqlTools.SqlBreakdown.Expressions;
using SqlTools.SqlBreakdown.Expressions.Literals;
using SqlTools.SqlBreakdown.Interfaces;

namespace SqlTools.SqlBreakdown.Tests.Classes;

/// <summary>
/// <see cref="SqlExpressionClause.GetExpressions"/> (#136): what the clause hands the parser, split on
/// top-level commas or whole, and how a parse failure is reported.
/// </summary>
[TestFixture]
public class SqlExpressionClauseTests
{
    /// <summary>Records each statement it is asked to parse; "boom" fails.</summary>
    private sealed class RecordingParser : IStatementExpressionParser
    {
        public List<string> Inputs { get; } = [];

        public Expression Parse(string sqlStatement)
        {
            if (sqlStatement.Trim() == "boom")
            {
                throw new InvalidOperationException("bad input");
            }

            Inputs.Add(sqlStatement);
            return new StringLiteralExpression(sqlStatement);
        }

        public bool TryParse(string sqlStatement, out Expression result) =>
            throw new NotSupportedException();

        public bool TryParse(string sqlStatement, out Expression result, out string errorMessage) =>
            throw new NotSupportedException();
    }

    [Test]
    public void Constructor_StartsWithAnEmptyClause()
    {
        var clause = new SqlExpressionClause();

        Assert.That(clause.Clause, Is.Empty);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void GetExpressions_BlankClause_ReturnsNothingWithoutCallingTheParser(string text)
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true) { Clause = text };

        var expressions = clause.GetExpressions(parser);

        Assert.Multiple(() =>
        {
            Assert.That(expressions, Is.Empty);
            Assert.That(parser.Inputs, Is.Empty);
        });
    }

    [Test]
    public void GetExpressions_NoSplit_ParsesTheWholeClause()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause { Clause = "a = 1, b" };

        var expressions = clause.GetExpressions(parser).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expressions, Has.Count.EqualTo(1));
            Assert.That(parser.Inputs, Is.EqualTo(new[] { "a = 1, b" }));
        });
    }

    [Test]
    public void GetExpressions_Split_ParsesEachTrimmedItem()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true) { Clause = "a, b ,c" };

        var expressions = clause.GetExpressions(parser).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(expressions, Has.Count.EqualTo(3));
            Assert.That(parser.Inputs, Is.EqualTo(new[] { "a", "b", "c" }));
        });
    }

    [Test]
    public void GetExpressions_Split_IgnoresCommasInsideParenthesesQuotesAndBrackets()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true)
        {
            Clause = "COALESCE(a, b), 'x,y', \"p,q\", [c,d]"
        };

        _ = clause.GetExpressions(parser);

        Assert.That(parser.Inputs, Is.EqualTo(new[] { "COALESCE(a, b)", "'x,y'", "\"p,q\"", "[c,d]" }));
    }

    [Test]
    public void GetExpressions_Split_KeepsAnEscapedComma()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true) { Clause = @"a\,b, c" };

        _ = clause.GetExpressions(parser);

        Assert.That(parser.Inputs, Is.EqualTo(new[] { @"a\,b", "c" }));
    }

    [Test]
    public void GetExpressions_Split_SkipsEmptyItems()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true) { Clause = "a,, b," };

        _ = clause.GetExpressions(parser);

        Assert.That(parser.Inputs, Is.EqualTo(new[] { "a", "b" }));
    }

    [Test]
    public void GetExpressions_Split_ParserFails_ThrowsFormatExceptionNamingTheItem()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause(splitOnComma: true) { Clause = "a,boom" };

        var ex = Assert.Throws<FormatException>(() => clause.GetExpressions(parser));

        Assert.Multiple(() =>
        {
            Assert.That(ex?.Message, Is.EqualTo("Failed to parse expression 'boom': bad input"));
            Assert.That(ex?.InnerException, Is.InstanceOf<InvalidOperationException>());
        });
    }

    [Test]
    public void GetExpressions_NoSplit_ParserFails_ThrowsFormatException()
    {
        var parser = new RecordingParser();
        var clause = new SqlExpressionClause { Clause = "boom" };

        var ex = Assert.Throws<FormatException>(() => clause.GetExpressions(parser));

        Assert.Multiple(() =>
        {
            Assert.That(ex?.Message, Is.EqualTo("Failed to parse expression: bad input"));
            Assert.That(ex?.InnerException, Is.InstanceOf<InvalidOperationException>());
        });
    }
}
