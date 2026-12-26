using SqlTools.DialectTests;

namespace SqlTools.SqlAnywhere.Tests.SqlAnywhere;

// The tests every dialect shares (#248), run for SQL Anywhere (#184) in both of its dialects.

[TestFixture]
public class WatcomContractTests : ContractTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomRowCountTests : RowCountTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomSortDirectionTests : SortDirectionTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomWrittenBackTests : WrittenBackTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomFormatAndCloneTests : FormatAndCloneTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomCollectionTests : CollectionTests<WatcomDialect>
{
}

[TestFixture]
public class TransactSqlContractTests : ContractTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlRowCountTests : RowCountTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlSortDirectionTests : SortDirectionTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlWrittenBackTests : WrittenBackTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlFormatAndCloneTests : FormatAndCloneTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlCollectionTests : CollectionTests<TransactSqlDialect>
{
}

[TestFixture]
public class WatcomWithClauseTests : WithClauseTests<WatcomDialect>
{
}

[TestFixture]
public class WatcomRecursiveCTETests : RecursiveCTETests<WatcomDialect>
{
}

[TestFixture]
public class TransactSqlWithClauseTests : WithClauseTests<TransactSqlDialect>
{
}

[TestFixture]
public class TransactSqlRecursiveCTETests : RecursiveCTETests<TransactSqlDialect>
{
}
