using SqlTools.Shared.Tests;

namespace SqlTools.Sqlite.Tests.Sqlite;

/// <summary>Sqlite's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Sqlite.QueryBreakdown();

    protected override string Column => "\"t\".\"id\"";

    protected override string Parameter => "@since";
}
