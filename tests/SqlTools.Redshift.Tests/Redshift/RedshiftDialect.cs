using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Redshift.Tests.Redshift;

/// <summary>What's particular to Redshift in the tests every dialect shares (#248, #182).</summary>
public class RedshiftDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Redshift.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.Redshift.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.Redshift.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.Redshift.QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string Column => "\"t\".\"id\"";

    public override string Parameter => "$1";

    public override string Key => "@since";

    public override bool BackslashEscapes => true;

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"'a  ''b''  c'",
        @"'it\'s  x'",
        @"'C:\\'",
        @"""my  column""",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
    ];
}
