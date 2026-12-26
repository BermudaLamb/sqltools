using SqlTools.DialectTests;

namespace SqlTools.MariaDb.Tests.MariaDb;

// The tests every dialect shares (#248), run for MariaDb.

[TestFixture]
public class ContractTests : ContractTests<MariaDbDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<MariaDbDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<MariaDbDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<MariaDbDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : HashCommentFormatTests<MariaDbDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<MariaDbDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<MariaDbDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<MariaDbDialect>
{
}
