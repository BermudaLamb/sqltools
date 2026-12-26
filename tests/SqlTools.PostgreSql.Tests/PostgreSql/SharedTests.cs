using SqlTools.DialectTests;

namespace SqlTools.PostgreSql.Tests.PostgreSql;

// The tests every dialect shares (#248), run for PostgreSql.

[TestFixture]
public class ContractTests : ContractTests<PostgreSqlDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<PostgreSqlDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<PostgreSqlDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<PostgreSqlDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<PostgreSqlDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<PostgreSqlDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<PostgreSqlDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<PostgreSqlDialect>
{
}
