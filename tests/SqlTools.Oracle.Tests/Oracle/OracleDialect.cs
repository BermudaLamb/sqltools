using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Oracle.Tests.Oracle;

/// <summary>What's particular to Oracle in the tests every dialect shares (#248).</summary>
public class OracleDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Oracle.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.Oracle.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.Oracle.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.Oracle.QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string Column => "\"t\".\"id\"";

    public override string Parameter => ":since";

    public override string FiveRows => "FETCH NEXT 5 ROWS ONLY";

    public override string TenRowsAfterTwenty => "OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"q'[it's  x]'",
        @"q'!it's  x!'",
    ];

    public override IEnumerable<string> PrefixedStrings =>
    [
        "q'[it's  (FROM, x -- y]'",
        "q'{it's  (FROM, x}'",
        "q'(it's  FROM, x)'",
        "q'<it's  (FROM, x>'",
        "Q'!it's  (FROM, x!'",
        "nq'[it's  (FROM, x]'",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
        "q'[x\n   y]'",
    ];
}
