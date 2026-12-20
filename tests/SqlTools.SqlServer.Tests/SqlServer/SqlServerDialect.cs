using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.SqlServer.Tests.SqlServer;

/// <summary>What's particular to SqlServer in the tests every dialect shares (#248).</summary>
public class SqlServerDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.SqlServer.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.SqlServer.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.SqlServer.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.SqlServer.QueryBreakdownCollection();
        collection.ParseBatch(script);
        return collection;
    }

    public override string StatementSeparator => "GO";

    public override string Column => "[t].[id]";

    public override string Parameter => "@since";

    public override string FiveRows => "OFFSET 0 ROWS FETCH NEXT 5 ROWS ONLY";

    public override string TenRowsAfterTwenty => "OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"[a  b]",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
    ];
}
