using SqlTools.DialectTests;

namespace SqlTools.Snowflake.Tests.Snowflake;

// The tests every dialect shares (#248), run for Snowflake.

[TestFixture]
public class ContractTests : ContractTests<SnowflakeDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<SnowflakeDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<SnowflakeDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<SnowflakeDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<SnowflakeDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<SnowflakeDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<SnowflakeDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<SnowflakeDialect>
{
}
