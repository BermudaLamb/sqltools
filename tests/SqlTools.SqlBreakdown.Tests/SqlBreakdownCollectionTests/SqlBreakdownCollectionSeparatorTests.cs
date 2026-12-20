using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlBreakdown.Tests.SqlBreakdownCollectionTests;

/// <summary>
/// Unit tests for SqlBreakdownCollection with custom separators.
/// </summary>
[TestFixture]
public class SqlBreakdownCollectionSeparatorTests : SqlBreakdownCollectionTestBase
{
    [Test]
    public void ParseBatch_WithSemicolonSeparator_ParsesSuccessfully()
    {
        // Arrange
        var collection = new SqlBreakdownCollection();
        var batchSql = @"
            SELECT * FROM Users
            ;
            SELECT * FROM Orders
            ;
            SELECT * FROM Products
            ";

        // Act
        collection.ParseBatch(batchSql, ";");

        // Assert
        Assert.That(collection, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(collection.GetRawStatementAt(0), Does.Contain("Users"));
            Assert.That(collection.GetRawStatementAt(1), Does.Contain("Orders"));
            Assert.That(collection.GetRawStatementAt(2), Does.Contain("Products"));
        });
    }

    [Test]
    public void ParseBatch_WithCustomSeparator_ParsesSuccessfully()
    {
        // Arrange
        var collection = new SqlBreakdownCollection();
        var batchSql = @"
            INSERT INTO Users VALUES (1, 'John')
            ~~~
            INSERT INTO Users VALUES (2, 'Jane')
            ~~~
            INSERT INTO Users VALUES (3, 'Bob')
            ";

        // Act
        collection.ParseBatch(batchSql, "~~~");

        // Assert
        Assert.That(collection, Has.Count.EqualTo(3));
        Assert.That(collection.RawStatements, Has.Count.EqualTo(3));
    }

    [Test]
    public void ParseBatch_SemicolonInAStringOrComment_SeparatesNothing()
    {
        // #239: a semicolon separates wherever it is, but not in a string, a quoted name or a comment.
        var collection = new SqlBreakdownCollection();

        collection.ParseBatch("SELECT 'a;b' AS [c;d] FROM t; SELECT 1 /* ; */;\n-- e;\nSELECT 2", ";");

        Assert.That(collection.RawStatements, Is.EqualTo(new[] { "SELECT 'a;b' AS [c;d] FROM t", "SELECT 1 /* ; */", "-- e;\nSELECT 2" }));
    }

    [Test]
    public void ParseBatch_GoInAStringOrComment_SeparatesNothing()
    {
        // #239: a GO line inside a string or a block comment is text.
        var collection = new SqlBreakdownCollection();

        collection.ParseBatch("SELECT 'x\nGO\ny' AS v\nGO\n/*\nGO\n*/ SELECT 2");

        var nl = Environment.NewLine;
        Assert.That(collection.RawStatements, Is.EqualTo(new[] { $"SELECT 'x{nl}GO{nl}y' AS v", $"/*{nl}GO{nl}*/ SELECT 2" }));
    }

    [Test]
    public void GetCombinedSql_SemicolonSeparator_EndsEachStatementButTheLast()
    {
        // #239: a statement ending in a line comment gets its semicolon on a line of its own.
        var collection = new SqlBreakdownCollection(
        [
            new MockSqlBreakdown("SELECT 1"),
            new MockSqlBreakdown("SELECT 2 -- two"),
            new MockSqlBreakdown("SELECT 3;"),
            new MockSqlBreakdown("SELECT 4"),
        ]);

        var nl = Environment.NewLine;
        Assert.That(
            collection.GetCombinedSql(true, ";"),
            Is.EqualTo($"SELECT 1;{nl}{nl}SELECT 2 -- two{nl};{nl}{nl}SELECT 3;{nl}{nl}SELECT 4"));
    }

    [Test]
    public void Separator_SetToWhiteSpace_IsTheDefaultAgain()
    {
        var collection = new SqlBreakdownCollection { Separator = ";" };

        collection.Separator = " ";

        Assert.That(collection.Separator, Is.EqualTo("GO"));
    }
}
