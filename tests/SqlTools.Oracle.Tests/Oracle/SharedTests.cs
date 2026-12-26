using SqlTools.DialectTests;

namespace SqlTools.Oracle.Tests.Oracle;

// The tests every dialect shares (#248), run for Oracle.

[TestFixture]
public class ContractTests : ContractTests<OracleDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<OracleDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<OracleDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<OracleDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<OracleDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<OracleDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<OracleDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<OracleDialect>
{
}
