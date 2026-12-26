using SqlTools.DialectTests;

namespace SqlTools.SqlServer.Tests.SqlServer;

// The tests every dialect shares (#248), run for SqlServer.

[TestFixture]
public class ContractTests : ContractTests<SqlServerDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<SqlServerDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<SqlServerDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<SqlServerDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<SqlServerDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<SqlServerDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<SqlServerDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<SqlServerDialect>
{
}
