using SqlTools.Shared.Tests;

namespace SqlTools.MariaDb.Tests.MariaDb;

/// <summary>MariaDb's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.MariaDb.QueryBreakdown();

    protected override string Column => "`t`.`id`";

    protected override string Parameter => "@since";
}
