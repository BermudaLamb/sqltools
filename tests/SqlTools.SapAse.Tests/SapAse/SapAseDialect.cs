using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SapAse.Tests.SapAse;

/// <summary>What's particular to SAP ASE in the tests every dialect shares (#248, #183).</summary>
public class SapAseDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.SapAse.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.SapAse.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.SapAse.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.SapAse.QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string StatementSeparator => "go";

    public override string Column => "[t].[id]";

    public override string Parameter => "@since";

    public override string FiveRows => "TOP 5";

    public override string TenRowsAfterTwenty => "ROWS LIMIT 10 OFFSET 20";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"[a  b]",
        @"""my  column""",
        @"'C:\'",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
    ];
}
