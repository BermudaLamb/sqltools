using SqlTools.DialectTests;

namespace SqlTools.Redshift.Tests.Redshift;

// The tests every dialect shares (#248), run for Redshift (#182).

[TestFixture]
public class ContractTests : ContractTests<RedshiftDialect>
{
}

[TestFixture]
public class RowCountTests : RowCountTests<RedshiftDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<RedshiftDialect>
{
}

[TestFixture]
public class WrittenBackTests : WrittenBackTests<RedshiftDialect>
{
}

[TestFixture]
public class FormatAndCloneTests : FormatAndCloneTests<RedshiftDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<RedshiftDialect>
{
}

[TestFixture]
public class WithClauseTests : WithClauseTests<RedshiftDialect>
{
}

[TestFixture]
public class RecursiveCTETests : RecursiveCTETests<RedshiftDialect>
{
}
