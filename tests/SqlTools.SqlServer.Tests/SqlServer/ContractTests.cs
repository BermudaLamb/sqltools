using SqlTools.Shared.Tests;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>SqlServer's queries, used through the base type (#244).</summary>
[TestFixture]
public class ContractTests : DialectContractTests
{
    protected override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.SqlServer.QueryBreakdown();

    protected override string Column => "[t].[id]";

    protected override string Parameter => "@since";

    protected override string FiveRows => "OFFSET 0 ROWS FETCH NEXT 5 ROWS ONLY";
}
