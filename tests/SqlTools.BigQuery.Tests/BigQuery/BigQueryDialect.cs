using SqlTools.DialectTests;

namespace SqlTools.BigQuery.Tests.BigQuery;

/// <summary>What's particular to BigQuery in the tests every dialect shares (#248).</summary>
public class BigQueryDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.BigQuery.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.BigQuery.QueryBreakdown.Parse(sql);

    public override string Column => "`t`.`id`";

    public override string Parameter => "@since";

    public override bool BackslashEscapes => true;

    public override IEnumerable<string> Strings =>
    [
        @"'it\'s  x'",
        @"""it\""s  x""",
        @"r'\d  x'",
        @"""""""a "" b  c""""""",
        @"'''it's  x'''",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        @"'it\'s
   y'",
    ];
}
