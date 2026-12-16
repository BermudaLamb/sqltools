using SqlTools.Shared.Tests;

namespace SqlTools.MySql.Tests.MySql;

/// <summary>MySql's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.MySql.QueryBreakdown();

    protected override string Column => "`t`.`id`";

    protected override string Parameter => "@since";
}
