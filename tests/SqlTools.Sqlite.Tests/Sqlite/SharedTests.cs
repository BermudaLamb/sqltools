using SqlTools.DialectTests;

namespace SqlTools.Sqlite.Tests.Sqlite;

// The tests every dialect shares (#248), run for Sqlite.

[TestFixture]
public class ContractTests : ContractTests<SqliteDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<SqliteDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<SqliteDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<SqliteDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<SqliteDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<SqliteDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<SqliteDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<SqliteDialect>
{
}
