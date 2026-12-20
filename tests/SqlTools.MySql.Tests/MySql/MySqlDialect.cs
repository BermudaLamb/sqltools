using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.MySql.Tests.MySql;

/// <summary>What's particular to MySql in the tests every dialect shares (#248).</summary>
public class MySqlDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.MySql.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.MySql.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.MySql.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.MySql.QueryBreakdownCollection();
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
