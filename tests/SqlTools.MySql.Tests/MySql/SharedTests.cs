using SqlTools.DialectTests;

namespace SqlTools.MySql.Tests.MySql;

// The tests every dialect shares (#248), run for MySql.

[TestFixture]
public class ContractTests : ContractTests<MySqlDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<MySqlDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<MySqlDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<MySqlDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : HashCommentFormatTests<MySqlDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<MySqlDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<MySqlDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<MySqlDialect>
{
}
