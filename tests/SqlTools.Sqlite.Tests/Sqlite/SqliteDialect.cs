using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Sqlite.Tests.Sqlite;

/// <summary>What's particular to Sqlite in the tests every dialect shares (#248).</summary>
public class SqliteDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Sqlite.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.Sqlite.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.Sqlite.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.Sqlite.QueryBreakdownCollection();
        collection.ParseScript(script);
        return collection;
    }

    public override string Column => "\"t\".\"id\"";

    public override string Parameter => "@since";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"""a  b""",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
    ];
}
