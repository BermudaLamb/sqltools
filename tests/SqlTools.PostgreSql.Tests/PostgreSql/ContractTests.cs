using SqlTools.Shared.Tests;

namespace SqlTools.PostgreSql.Tests.PostgreSql;

/// <summary>PostgreSql's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.PostgreSql.QueryBreakdown();

    protected override string Column => "\"t\".\"id\"";

    protected override string Parameter => "$1";

    protected override string Key => "@since";
}
