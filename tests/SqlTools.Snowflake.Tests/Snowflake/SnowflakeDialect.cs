using SqlTools.DialectTests;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.Snowflake.Tests.Snowflake;

/// <summary>What's particular to Snowflake in the tests every dialect shares (#248).</summary>
public class SnowflakeDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.Snowflake.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.Snowflake.QueryBreakdown.Parse(sql);

    public override SqlBreakdownCollection CreateCollection() => new Breakdowns.Snowflake.QueryBreakdownCollection();

    public override SqlBreakdownCollection ParseScript(string script)
    {
        var collection = new Breakdowns.Snowflake.QueryBreakdownCollection();
        collection.ParseBatch(script);
        return collection;
    }

    public override string Column => "t.id";

    // Snowflake stores parameters with both @ and : formats.
    public override bool IsMergedStatusKey(string key) => key.Contains("Status") && (key.StartsWith('@') || key.StartsWith(':'));

    public override string Parameter => ":since";

    public override bool BackslashEscapes => true;

    public override IEnumerable<string> Strings =>
    [
        @"'it\'s  x'",
        @"'C:\\'",
        @"$$it's  x$$",
    ];

    public override IEnumerable<string> PrefixedStrings =>
    [
        "$$it's  (FROM, x -- y$$",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        @"'it\'s
   y'",
    ];
}
