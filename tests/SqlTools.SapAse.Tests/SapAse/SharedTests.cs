using SqlTools.DialectTests;

namespace SqlTools.SapAse.Tests.SapAse;

// The tests every dialect shares (#248), run for SAP ASE (#183). ContractTests, WrittenBackTests and
// FormatAndCloneTests aren't run: each has tests that read or write a CTE, which ASE doesn't have. What they check
// that ASE has is in SharedBehaviourTests.

[TestFixture]
public class RowCountTests : RowCountTests<SapAseDialect>
{
}

[TestFixture]
public class SortDirectionTests : SortDirectionTests<SapAseDialect>
{
}

[TestFixture]
public class CollectionTests : CollectionTests<SapAseDialect>
{
}

// Not WithClauseTests or RecursiveCTETests (#319): SAP ASE has no common table expressions, and GetSql refuses a WITH.
