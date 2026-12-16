using SqlTools.Shared.Tests;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>Snowflake's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Snowflake.QueryBreakdown();

    protected override string Column => "t.id";

    protected override string Parameter => ":since";
}
