using SqlTools.DialectTests;

namespace SqlTools.BigQuery.Tests.BigQuery;

// The tests every dialect shares (#248), run for BigQuery.

[TestFixture]
public class ContractTests : ContractTests<BigQueryDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<BigQueryDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<BigQueryDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<BigQueryDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : HashCommentFormatTests<BigQueryDialect>
{
    [Test]
    public void GetFormattedSql_NameWithDashes_IsKeptAsWritten()
    {
        var query = Dialect.Parse("SELECT id - 1 FROM my-project.sales.orders");

        Assert.That(Lines(query.GetFormattedSql()), Does.Contain("my-project.sales.orders").And.Contain("id - 1"));
    }
}

[TestFixture]
public class CollectionTests : CollectionTests<BigQueryDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<BigQueryDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<BigQueryDialect>
{
}
