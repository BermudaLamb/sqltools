using SqlTools.DialectTests;

namespace SqlTools.PostgreSql.Tests.PostgreSql;

/// <summary>What's particular to PostgreSql in the tests every dialect shares (#248).</summary>
public class PostgreSqlDialect : Dialect
{
    public override Breakdowns.SqlServer.QueryBreakdown Create() => new Breakdowns.PostgreSql.QueryBreakdown();

    public override Breakdowns.SqlServer.QueryBreakdown Parse(string sql) => Breakdowns.PostgreSql.QueryBreakdown.Parse(sql);

    public override string Column => "\"t\".\"id\"";

    public override string Parameter => "$1";

    public override string Key => "@since";

    public override IEnumerable<string> Strings =>
    [
        @"'it''s  x'",
        @"E'it\'s  x'",
        @"E'a''b\'  c'",
        @"$$it's  x$$",
        @"$q$it's  $$  x$q$",
    ];

    public override IEnumerable<string> PrefixedStrings =>
    [
        "$$it's  (FROM, x -- y$$",
        "$tag$it's  $$ (FROM, x$tag$",
        @"E'it\'s  (FROM, x'",
    ];

    public override IEnumerable<string> LongStrings =>
    [
        "'it''s\n   -- y'",
        @"E'it\'s
   y'",
        "$$x\n   y$$",
    ];
}
