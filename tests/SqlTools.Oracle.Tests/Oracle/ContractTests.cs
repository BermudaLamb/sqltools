using SqlTools.Shared.Tests;

namespace SqlTools.Oracle.Tests.Oracle;

/// <summary>Oracle's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Oracle.QueryBreakdown();

    protected override string Column => "\"t\".\"id\"";

    protected override string Parameter => ":since";

    protected override string FiveRows => "FETCH NEXT 5 ROWS ONLY";
}
