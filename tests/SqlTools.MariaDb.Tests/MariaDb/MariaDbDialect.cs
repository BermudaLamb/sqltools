using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.MariaDb.Tests.MariaDb;

/// <summary>What's particular to MariaDb in the tests every dialect shares (#248).</summary>
public class MariaDbDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.MariaDb.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.MariaDb.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.MariaDb.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.MariaDb.QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string Column => "`t`.`id`";

    public override string Parameter => "@since";

    public override bool BackslashEscapes => true;

    public override IEnumerable<string> Strings =>
    [
        @"'it\'s  x'",
        @"""it\""s  x""",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        @"'it\'s
   y'",
    ];
}
